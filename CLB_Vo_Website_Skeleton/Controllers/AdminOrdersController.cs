using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("shop-management")]
[Route("admin/orders")]
public class AdminOrdersController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IAuditService _auditService;

    public AdminOrdersController(AppDbContext db, UserManager<IdentityUser> userManager, IAuditService auditService)
    {
        _db = db;
        _userManager = userManager;
        _auditService = auditService;
    }

    // ==================== DANH SÁCH ĐƠN HÀNG ====================
    [HttpGet("")]
    public async Task<IActionResult> Index(string? status, string? keyword, int page = 1)
    {
        var query = _db.Orders.IgnoreQueryFilters().AsNoTracking()
            .Include(o => o.Items).Include(o => o.Member).AsQueryable();

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<OrderStatus>(status, out var st))
            query = query.Where(o => o.Status == st);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var search = keyword.Trim();
            if (int.TryParse(search, out var orderId))
                query = query.Where(o => o.Id == orderId);
            else
                query = query.Where(o => o.Member != null && o.Member.FullName.Contains(search));
        }

        var orders = await PagedList<Order>.CreateAsync(
            query.OrderByDescending(o => o.CreatedAt), page, 10, HttpContext.RequestAborted);
        
        ViewBag.StatusFilter = status;
        ViewBag.Keyword = keyword;
        ViewBag.Page = orders.Page;
        ViewBag.TotalPages = orders.TotalPages;
        ViewBag.TotalCount = orders.TotalCount;
        return View(orders);
    }

    [HttpGet("detail/{id}")]
    public async Task<IActionResult> Detail(int id)
    {
        var order = await _db.Orders.IgnoreQueryFilters()
            .Include(o => o.Items).Include(o => o.Member)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return NotFound();
        return View(order);
    }

    [HttpPost("update-status/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, OrderStatus status)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(status))
        {
            TempData["Error"] = "Trạng thái đơn hàng không hợp lệ.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var result = await OrderStatusService.UpdateStatusAsync(_db, id, status);
        switch (result)
        {
            case OrderStatusUpdateResult.NotFound:
                return NotFound();
            case OrderStatusUpdateResult.AlreadyCancelled:
                TempData["Error"] = "Đơn đã hủy không thể chuyển sang trạng thái khác.";
                break;
            case OrderStatusUpdateResult.StockConflict:
                TempData["Error"] = "Tồn kho vừa được cập nhật bởi thao tác khác. Trạng thái đơn chưa đổi; vui lòng thử lại.";
                break;
            case OrderStatusUpdateResult.InvalidTransition:
                TempData["Error"] = "Không thể cập nhật trạng thái đơn hàng.";
                break;
            default:
                await _auditService.LogAsync("UpdateStatus", "Order", id.ToString(),
                    status == OrderStatus.Cancelled ? "Hủy đơn và hoàn kho." : $"Đổi trạng thái đơn thành {status}.");
                TempData["Success"] = status == OrderStatus.Cancelled
                    ? "Đã hủy đơn hàng và hoàn lại tồn kho."
                    : "Đã cập nhật trạng thái đơn hàng.";
                break;
        }
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ==================== POS BÁN HÀNG ====================
    [HttpGet("pos")]
    public async Task<IActionResult> POS()
    {
        ViewBag.Products = await _db.Products
            .Where(p => p.IsActive && p.Stock > 0)
            .ToListAsync();
            
        ViewBag.Members = await _db.Members
            .OrderBy(m => m.FullName)
            .ToListAsync();

        return View();
    }

    // Tìm đến hàm PosCheckout và thay thế bằng đoạn này:
[HttpPost("pos-checkout")]
[ValidateAntiForgeryToken]
public async Task<IActionResult> PosCheckout(string cartData, int? memberId, string paymentMethod, string? note)
{
    if (string.IsNullOrEmpty(cartData))
    {
        TempData["Error"] = "Giỏ hàng trống.";
        return RedirectToAction(nameof(POS));
    }

    List<CartItemDTO>? requestedItems;
    try
    {
        requestedItems = JsonSerializer.Deserialize<List<CartItemDTO>>(cartData);
    }
    catch (JsonException)
    {
        TempData["Error"] = "Dữ liệu giỏ hàng không hợp lệ.";
        return RedirectToAction(nameof(POS));
    }

    if (requestedItems == null || !requestedItems.Any())
    {
        TempData["Error"] = "Dữ liệu giỏ hàng không hợp lệ.";
        return RedirectToAction(nameof(POS));
    }

    if (requestedItems.Any(item => item.ProductId <= 0 || item.Quantity <= 0))
    {
        TempData["Error"] = "Sản phẩm hoặc số lượng trong giỏ hàng không hợp lệ.";
        return RedirectToAction(nameof(POS));
    }

    var groupedItems = requestedItems
        .GroupBy(item => item.ProductId)
        .Select(group => new { ProductId = group.Key, Quantity = group.Sum(item => (long)item.Quantity) })
        .ToList();

    if (groupedItems.Any(item => item.Quantity > int.MaxValue))
    {
        TempData["Error"] = "Tổng số lượng sản phẩm không hợp lệ.";
        return RedirectToAction(nameof(POS));
    }

    var cartItems = groupedItems
        .Select(item => new CartItemDTO { ProductId = item.ProductId, Quantity = (int)item.Quantity })
        .ToList();

    var user = await _userManager.GetUserAsync(User);

    using var transaction = await _db.Database.BeginTransactionAsync();
    try
    {
        var order = new Order
        {
            MemberId = memberId,
            CreatedByUserId = user?.Id ?? "POS",
            Status = OrderStatus.Paid,
            PaymentMethod = paymentMethod,
            Note = note,
            TotalAmount = 0,
            Items = new List<OrderItem>()
        };

        decimal total = 0;

        foreach (var item in cartItems)
        {
            var product = await _db.Products.FindAsync(item.ProductId);
            if (product == null) throw new Exception($"Sản phẩm ID {item.ProductId} không tồn tại.");
            if (!product.IsActive) throw new Exception($"Sản phẩm '{product.Name}' đã ngừng bán.");
            if (product.Stock < item.Quantity) throw new Exception($"Sản phẩm '{product.Name}' không đủ tồn kho (còn {product.Stock}).");

            product.Stock -= item.Quantity;

            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = item.Quantity
            });
            
            total += (product.Price * item.Quantity);
        }

        order.TotalAmount = total;
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
        
        TempData["Success"] = $"Thanh toán thành công! Mã đơn: #{order.Id}.";
        return RedirectToAction(nameof(PrintBill), new { id = order.Id });
    }
    catch (Exception ex)
    {
        await transaction.RollbackAsync();
        TempData["Error"] = "Lỗi thanh toán: " + ex.Message;
        return RedirectToAction(nameof(POS));
    }
}

    // In hóa đơn
    [HttpGet("print/{id}")]
    public async Task<IActionResult> PrintBill(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .Include(o => o.Member)
            .FirstOrDefaultAsync(o => o.Id == id);
            
        if (order == null) return NotFound();
        return View(order);
    }

    public class CartItemDTO
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }
}