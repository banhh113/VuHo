using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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
    private readonly IEmailService _emailService;
    private readonly InventoryLedgerService _inventory;

    public AdminOrdersController(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        IAuditService auditService,
        IEmailService emailService,
        InventoryLedgerService inventory)
    {
        _db = db;
        _userManager = userManager;
        _auditService = auditService;
        _emailService = emailService;
        _inventory = inventory;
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

    [HttpGet("edit/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var order = await _db.Orders.IgnoreQueryFilters()
            .Include(item => item.Items)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (order == null) return NotFound();
        if (order.Status != OrderStatus.Pending)
        {
            TempData["Error"] = "Chỉ có thể chỉnh sửa đơn hàng đang chờ xử lý. Đơn đã thanh toán cần quy trình điều chỉnh riêng.";
            return RedirectToAction(nameof(Detail), new { id });
        }
        if (await _db.DiscountRedemptions.AnyAsync(redemption => redemption.OrderId == id))
        {
            TempData["Error"] = "Đơn đã áp dụng mã giảm giá không thể sửa sản phẩm để tránh làm sai lịch sử giảm giá.";
            return RedirectToAction(nameof(Detail), new { id });
        }
        if (order.Items.Any(item => !item.ProductId.HasValue))
        {
            TempData["Error"] = "Đơn hàng có sản phẩm đã hết thời hạn lưu trong thùng rác nên không thể chỉnh sửa danh sách sản phẩm.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var model = new AdminOrderEditViewModel
        {
            Id = order.Id,
            MemberId = order.MemberId,
            PaymentMethod = order.PaymentMethod,
            Note = order.Note,
            IsCancelled = order.Status == OrderStatus.Cancelled,
            Items = order.Items.Select(item => new AdminOrderItemEditViewModel
            {
                Id = item.Id,
                ProductId = item.ProductId ?? 0,
                ProductName = item.ProductName,
                UnitPrice = item.UnitPrice,
                Quantity = item.Quantity
            }).ToList()
        };

        await PopulateOrderEditOptionsAsync(model);
        return View(model);
    }

    [HttpPost("edit/{id:int}")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AdminOrderEditViewModel model)
    {
        if (id != model.Id) return NotFound();

        var items = model.Items ?? new List<AdminOrderItemEditViewModel>();
        model.Items = items;
        if (items.Count == 0)
            ModelState.AddModelError(nameof(model.Items), "Đơn hàng cần có ít nhất một sản phẩm.");
        if (string.IsNullOrWhiteSpace(model.PaymentMethod))
            ModelState.AddModelError(nameof(model.PaymentMethod), "Vui lòng chọn phương thức thanh toán.");

        if (model.MemberId.HasValue
            && !await _db.Members.IgnoreQueryFilters().AnyAsync(member => member.Id == model.MemberId.Value))
            ModelState.AddModelError(nameof(model.MemberId), "Hội viên không tồn tại.");

        var productIds = items.Select(item => item.ProductId).Distinct().ToArray();
        var products = await _db.Products.IgnoreQueryFilters()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id);
        var existingItemProductIds = await _db.OrderItems
            .Where(item => item.OrderId == id)
            .Select(item => item.ProductId)
            .ToArrayAsync();

        foreach (var item in items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
            {
                ModelState.AddModelError(nameof(model.Items), "Có sản phẩm không còn tồn tại.");
                continue;
            }

            if ((!product.IsActive || product.IsDeleted) && !existingItemProductIds.Contains(product.Id))
                ModelState.AddModelError(nameof(model.Items), $"Sản phẩm '{product.Name}' đã ngừng bán.");
        }

        var order = await _db.Orders.IgnoreQueryFilters()
            .Include(item => item.Items)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (order == null) return NotFound();
        if (order.Status != OrderStatus.Pending)
        {
            TempData["Error"] = "Chỉ có thể chỉnh sửa đơn hàng đang chờ xử lý. Đơn đã thanh toán cần quy trình điều chỉnh riêng.";
            return RedirectToAction(nameof(Detail), new { id });
        }
        if (await _db.DiscountRedemptions.AnyAsync(redemption => redemption.OrderId == id))
        {
            TempData["Error"] = "Đơn đã áp dụng mã giảm giá không thể sửa sản phẩm để tránh làm sai lịch sử giảm giá.";
            return RedirectToAction(nameof(Detail), new { id });
        }
        if (order.Items.Any(item => !item.ProductId.HasValue))
        {
            TempData["Error"] = "Đơn hàng có sản phẩm đã hết thời hạn lưu trong thùng rác nên không thể chỉnh sửa danh sách sản phẩm.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        if (!ModelState.IsValid)
        {
            model.IsCancelled = order.Status == OrderStatus.Cancelled;
            await PopulateOrderEditOptionsAsync(model, order.Items.Where(item => item.ProductId.HasValue).Select(item => item.ProductId!.Value));
            return View(model);
        }

        var requestedQuantities = items
            .GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(item => (long)item.Quantity));
        if (requestedQuantities.Values.Any(quantity => quantity > int.MaxValue))
        {
            ModelState.AddModelError(nameof(model.Items), "Tổng số lượng một sản phẩm vượt quá giới hạn.");
            model.IsCancelled = order.Status == OrderStatus.Cancelled;
            await PopulateOrderEditOptionsAsync(model, order.Items.Where(item => item.ProductId.HasValue).Select(item => item.ProductId!.Value));
            return View(model);
        }

        var oldQuantities = order.Items
            .Where(item => item.ProductId.HasValue)
            .GroupBy(item => item.ProductId!.Value)
            .ToDictionary(group => group.Key, group => group.Sum(item => (long)item.Quantity));

        decimal totalAmount;
        try
        {
            totalAmount = items.Aggregate(
                0m,
                (total, item) => checked(total + checked(item.UnitPrice * item.Quantity)));
        }
        catch (OverflowException)
        {
            ModelState.AddModelError(nameof(model.Items), "Tổng tiền đơn hàng vượt quá giới hạn.");
            model.IsCancelled = order.Status == OrderStatus.Cancelled;
            await PopulateOrderEditOptionsAsync(model, order.Items.Where(item => item.ProductId.HasValue).Select(item => item.ProductId!.Value));
            return View(model);
        }

        if (totalAmount > 999999999999999999m)
        {
            ModelState.AddModelError(nameof(model.Items), "Tổng tiền đơn hàng vượt quá giới hạn.");
            model.IsCancelled = order.Status == OrderStatus.Cancelled;
            await PopulateOrderEditOptionsAsync(model, order.Items.Where(item => item.ProductId.HasValue).Select(item => item.ProductId!.Value));
            return View(model);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var stockMovements = new List<InventoryMovement>();
        try
        {
            if (order.Status != OrderStatus.Cancelled)
            {
                var allProductIds = oldQuantities.Keys.Union(requestedQuantities.Keys).ToArray();
                var inventoryProducts = await _db.Products.IgnoreQueryFilters()
                    .Where(product => allProductIds.Contains(product.Id))
                    .ToDictionaryAsync(product => product.Id);

                foreach (var productId in allProductIds)
                {
                    var product = inventoryProducts[productId];
                    var oldQuantity = oldQuantities.TryGetValue(productId, out var oldValue) ? oldValue : 0;
                    var newQuantity = requestedQuantities.TryGetValue(productId, out var newValue) ? newValue : 0;
                    var adjustedStock = checked((long)product.Stock + oldQuantity - newQuantity);
                    if (adjustedStock < 0)
                    {
                        await transaction.RollbackAsync();
                        ModelState.AddModelError(nameof(model.Items),
                            $"Sản phẩm '{product.Name}' không đủ tồn kho cho số lượng mới.");
                        model.IsCancelled = false;
                        await PopulateOrderEditOptionsAsync(model, order.Items.Where(item => item.ProductId.HasValue).Select(item => item.ProductId!.Value));
                        return View(model);
                    }

                    if (adjustedStock > int.MaxValue)
                        throw new OverflowException();
                    var before = product.Stock;
                    product.Stock = (int)adjustedStock;
                    if (product.Stock != before)
                    {
                        stockMovements.Add(_inventory.CreateMovement(
                            product,
                            product.Stock > before ? InventoryMovementType.Inbound : InventoryMovementType.Outbound,
                            before,
                            product.Stock,
                            $"Điều chỉnh theo đơn hàng #{id}.",
                            $"order:{id}:edit:{Guid.NewGuid():N}:product:{product.Id}",
                            User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
                            User.Identity?.Name));
                    }
                }
            }

            order.MemberId = model.MemberId;
            order.PaymentMethod = model.PaymentMethod.Trim();
            order.Note = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim();
            order.TotalAmount = totalAmount;
            order.SubtotalAmount = totalAmount;
            order.DiscountAmount = 0;
            order.DiscountCodeId = null;
            order.DiscountCodeSnapshot = null;

            _db.OrderItems.RemoveRange(order.Items);
            order.Items = items.Select(item => new OrderItem
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName.Trim(),
                UnitPrice = item.UnitPrice,
                Quantity = item.Quantity
            }).ToList();

            _db.InventoryMovements.AddRange(stockMovements);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Sản phẩm vừa hết hàng hoặc đã thay đổi, vui lòng thử lại.";
            return RedirectToAction(nameof(Edit), new { id });
        }
        catch (OverflowException)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Số lượng tồn kho hoặc tổng tiền vượt quá giới hạn.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        await _auditService.LogAsync("Update", "Order", id.ToString(),
            "Admin đã cập nhật thông tin và sản phẩm đơn hàng.");
        TempData["Success"] = "Đã cập nhật đơn hàng.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost("update-status/{id}")]
    [Authorize(Roles = "Admin,Staff")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, OrderStatus status)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(status))
        {
            TempData["Error"] = "Trạng thái đơn hàng không hợp lệ.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        PackagePayment? linkedPayment = null;
        var shouldNotifyPaymentConfirmation = false;
        if (status is OrderStatus.Paid or OrderStatus.Completed)
        {
            linkedPayment = await _db.PackagePayments
                .Include(payment => payment.Member)
                .FirstOrDefaultAsync(payment => payment.LinkedOrderId == id);
            shouldNotifyPaymentConfirmation =
                linkedPayment != null && linkedPayment.Status != PackagePaymentStatus.Confirmed;
        }

        var result = await OrderStatusService.UpdateStatusAsync(
            _db, id, status, syncPackagePayment: true);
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
                TempData["Error"] = "Không thể cập nhật trạng thái đơn hàng hoặc thanh toán liên kết.";
                break;
            case OrderStatusUpdateResult.PackageNotStandardized:
                TempData["Error"] = "Gói tập liên kết với đơn này chưa có số buổi/tuần dạng số rõ ràng nên chưa thể kích hoạt. Admin bổ sung ô “Số buổi/tuần (số)” ở trang quản lý gói rồi thử lại — trạng thái đơn chưa đổi.";
                break;
            default:
                await _auditService.LogAsync("UpdateStatus", "Order", id.ToString(),
                    status == OrderStatus.Cancelled ? "Hủy đơn và hoàn kho." : $"Đổi trạng thái đơn thành {status}.");
                if (shouldNotifyPaymentConfirmation && linkedPayment != null)
                {
                    await _auditService.LogAsync("Confirm", "PackagePayment", linkedPayment.Id.ToString(),
                        "Xác nhận thanh toán thông qua đơn hàng liên kết.");
                    await SendPaymentConfirmationEmailAsync(linkedPayment);
                }
                TempData["Success"] = status == OrderStatus.Cancelled
                    ? "Đã hủy đơn hàng và hoàn lại tồn kho."
                    : "Đã cập nhật trạng thái đơn hàng.";
                break;
        }
        return RedirectToAction(nameof(Detail), new { id });
    }

    private async Task PopulateOrderEditOptionsAsync(
        AdminOrderEditViewModel model,
        IEnumerable<int>? existingProductIds = null)
    {
        model.Members = await _db.Members.IgnoreQueryFilters()
            .OrderBy(member => member.FullName)
            .Select(member => new SelectListItem(member.FullName, member.Id.ToString()))
            .ToListAsync();

        var existingIds = existingProductIds?.ToArray() ?? Array.Empty<int>();
        var products = await _db.Products.IgnoreQueryFilters()
            .Where(product => (product.IsActive && !product.IsDeleted) || existingIds.Contains(product.Id))
            .OrderBy(product => product.Name)
            .Select(product => new { product.Id, product.Name, product.Price })
            .ToListAsync();
        model.Products = products
            .Select(product => new SelectListItem(
                $"{product.Name} · {product.Price:N0} đ",
                product.Id.ToString()))
            .ToList();
    }

    private async Task SendPaymentConfirmationEmailAsync(PackagePayment payment)
    {
        var userId = payment.Member?.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return;

        var email = await _db.Users
            .Where(user => user.Id == userId)
            .Select(user => user.Email)
            .FirstOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(email))
        {
            await _emailService.SendEmailAsync(
                email,
                "Xác nhận thanh toán gói tập - CLB Vũ Hổ",
                $"Chào {payment.MemberName},\n\n"
                + $"CLB Vũ Hổ đã xác nhận khoản thanh toán {payment.Amount:N0} đ "
                + $"cho gói tập {payment.PackageName}.\nMã giao dịch: {payment.ReferenceCode}");
        }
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

    await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    try
    {
        var order = new Order
        {
            MemberId = memberId,
            CreatedByUserId = user?.Id ?? "POS",
            Status = OrderStatus.Paid,
            PaidAt = TimeHelper.NowVN(),
            PaymentMethod = paymentMethod,
            Note = note,
            TotalAmount = 0,
            SubtotalAmount = 0,
            DiscountAmount = 0,
            Items = new List<OrderItem>()
        };

        decimal total = 0;
        var stockChanges = new List<(Product Product, int Before, int After)>();

        foreach (var item in cartItems)
        {
            var product = await _db.Products.FindAsync(item.ProductId);
            if (product == null) throw new Exception($"Sản phẩm ID {item.ProductId} không tồn tại.");
            if (!product.IsActive) throw new Exception($"Sản phẩm '{product.Name}' đã ngừng bán.");
            if (product.Stock < item.Quantity) throw new Exception($"Sản phẩm '{product.Name}' không đủ tồn kho (còn {product.Stock}).");

            var stockBefore = product.Stock;
            product.Stock -= item.Quantity;
            stockChanges.Add((product, stockBefore, product.Stock));

            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = item.Quantity
            });
            
            total += (product.Price * item.Quantity);
        }

        order.SubtotalAmount = total;
        order.TotalAmount = total;
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        _db.InventoryMovements.AddRange(stockChanges.Select(change => _inventory.CreateMovement(
            change.Product,
            InventoryMovementType.Outbound,
            change.Before,
            change.After,
            $"Bán hàng tại quầy, đơn #{order.Id}.",
            $"order:{order.Id}:sale:product:{change.Product.Id}",
            user?.Id,
            user?.Email ?? user?.UserName)));
        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
        
        TempData["Success"] = $"Thanh toán thành công! Mã đơn: #{order.Id}.";
        return RedirectToAction(nameof(PrintBill), new { id = order.Id });
    }
    catch (DbUpdateConcurrencyException)
    {
        await transaction.RollbackAsync();
        TempData["Error"] = "Sản phẩm vừa hết hàng hoặc đã thay đổi, vui lòng thử lại";
        return RedirectToAction(nameof(POS));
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
