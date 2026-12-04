using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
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

    public AdminOrdersController(AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // ==================== DANH SÁCH ĐƠN HÀNG ====================
    [HttpGet("")]
    public async Task<IActionResult> Index(string? status)
    {
        var query = _db.Orders.Include(o => o.Items).AsQueryable();

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<OrderStatus>(status, out var st))
            query = query.Where(o => o.Status == st);

        var orders = await query.OrderByDescending(o => o.CreatedAt).ToListAsync();
        
        ViewBag.StatusFilter = status;
        return View(orders);
    }

    [HttpGet("detail/{id}")]
    public async Task<IActionResult> Detail(int id)
    {
        var order = await _db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return NotFound();
        return View(order);
    }

    [HttpPost("update-status/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, OrderStatus status)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound();

        order.Status = status;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật trạng thái đơn hàng.";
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

    var cartItems = JsonSerializer.Deserialize<List<CartItemDTO>>(cartData);
    if (cartItems == null || !cartItems.Any())
    {
        TempData["Error"] = "Dữ liệu giỏ hàng không hợp lệ.";
        return RedirectToAction(nameof(POS));
    }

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
            if (item.Quantity <= 0) throw new Exception("Số lượng sản phẩm phải lớn hơn 0.");

            var product = await _db.Products.FindAsync(item.ProductId);
            if (product == null) throw new Exception($"Sản phẩm ID {item.ProductId} không tồn tại.");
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