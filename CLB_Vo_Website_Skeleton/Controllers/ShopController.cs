using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Route("cua-hang")]
[RequireRolePermission("shop-use")]
public class ShopController : Controller
{
    private readonly AppDbContext _db;
    private readonly CartService _cart;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IAuditService _auditService;
    private readonly DiscountService _discounts;
    private readonly InventoryLedgerService _inventory;

    public ShopController(
        AppDbContext db, CartService cart, UserManager<IdentityUser> userManager, IAuditService auditService,
        DiscountService discounts, InventoryLedgerService inventory)
    {
        _db = db;
        _cart = cart;
        _userManager = userManager;
        _auditService = auditService;
        _discounts = discounts;
        _inventory = inventory;
    }

    [HttpGet("")]
    [AllowAnonymous]
    public async Task<IActionResult> Index(string? category, string? keyword, int page = 1)
    {
        var query = _db.Products.AsNoTracking().Include(p => p.Category).Where(p => p.IsActive).AsQueryable();

        if (!string.IsNullOrEmpty(category))
            query = query.Where(p => p.Category!.Name == category);

        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(p => p.Name.Contains(keyword));

        var products = await PagedList<Product>.CreateAsync(
            query.OrderByDescending(p => p.Id), page, 12, HttpContext.RequestAborted);
        
        ViewBag.Categories = await _db.ProductCategories.Where(c => c.IsActive).OrderBy(c => c.SortOrder).ToListAsync();
        ViewBag.CurrentCategory = category;
        ViewBag.Keyword = keyword;
        ViewBag.Page = products.Page;
        ViewBag.TotalPages = products.TotalPages;
        ViewBag.TotalCount = products.TotalCount;

        return View(products);
    }

    [HttpGet("chi-tiet/{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> Detail(int id)
    {
        var product = await _db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
        if (product == null) return NotFound();
        return View(product);
    }

    // ==================== GIỎ HÀNG ====================

    [HttpPost("them-vao-gio")]
    [Authorize] // Bắt buộc đăng nhập mới được thêm vào giỏ
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart([Bind(Prefix = "")] AddToCartInputModel input)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Số lượng không hợp lệ.";
            return RedirectToAction(nameof(Detail), new { id = input.ProductId });
        }

        var product = await _db.Products.FindAsync(input.ProductId);
        if (product == null || !product.IsActive) return NotFound();

        var cart = _cart.GetCart();
        var item = cart.FirstOrDefault(c => c.ProductId == input.ProductId);

        if (input.Quantity > product.Stock - (item?.Quantity ?? 0))
        {
            TempData["Error"] = $"Sản phẩm '{product.Name}' không đủ tồn kho.";
            return RedirectToAction(nameof(Detail), new { id = input.ProductId });
        }

        if (item != null)
        {
            item.Quantity += input.Quantity;
            item.ProductName = product.Name;
            item.ImageUrl = product.ImageUrl;
            item.UnitPrice = product.Price;
        }
        else
        {
            cart.Add(new CartItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                ImageUrl = product.ImageUrl,
                UnitPrice = product.Price,
                Quantity = input.Quantity
            });
        }

        _cart.SaveCart(cart);
        TempData["Success"] = "Đã thêm vào giỏ hàng.";
        return RedirectToAction(nameof(Cart));
    }

    [HttpGet("gio-hang")]
    [Authorize]
    public IActionResult Cart()
    {
        var cart = _cart.GetCart();
        return View(cart);
    }

    [HttpPost("cap-nhat-gio")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCart([Bind(Prefix = "")] CartQuantityInputModel input)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Số lượng phải ít nhất là 1.";
            return RedirectToAction(nameof(Cart));
        }

        var cart = _cart.GetCart();
        var item = cart.FirstOrDefault(c => c.ProductId == input.ProductId);
        if (item != null)
        {
            var product = await _db.Products.FindAsync(input.ProductId);
            if (product == null || !product.IsActive)
            {
                TempData["Error"] = "Sản phẩm không còn được bán.";
                return RedirectToAction(nameof(Cart));
            }

            if (input.Quantity > product.Stock)
            {
                TempData["Error"] = $"Sản phẩm '{product.Name}' chỉ còn {product.Stock} trong kho.";
                return RedirectToAction(nameof(Cart));
            }

            item.Quantity = input.Quantity;
            item.ProductName = product.Name;
            item.ImageUrl = product.ImageUrl;
            item.UnitPrice = product.Price;
            _cart.SaveCart(cart);
        }
        return RedirectToAction(nameof(Cart));
    }

    [HttpPost("xoa-khoi-gio")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public IActionResult RemoveFromCart(int productId)
    {
        if (!ModelState.IsValid || productId <= 0)
        {
            TempData["Error"] = "Sản phẩm không hợp lệ.";
            return RedirectToAction(nameof(Cart));
        }

        var cart = _cart.GetCart();
        cart.RemoveAll(c => c.ProductId == productId);
        _cart.SaveCart(cart);
        return RedirectToAction(nameof(Cart));
    }

    // ==================== ĐẶT HÀNG ====================

    [HttpGet("thanh-toan")]
    [Authorize]
    public IActionResult Checkout()
    {
        var cart = _cart.GetCart();
        if (!cart.Any()) return RedirectToAction(nameof(Index));
        return View(cart);
    }

    [HttpPost("kiem-tra-ma-giam-gia")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuoteDiscount(string? code)
    {
        var userId = _userManager.GetUserId(User);
        if (userId == null) return Unauthorized(new { error = "Vui lòng đăng nhập lại." });

        var cart = _cart.GetCart();
        var quantities = cart.GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(item => (long)item.Quantity));
        var productIds = quantities.Keys.ToArray();
        var products = await _db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id) && product.IsActive)
            .ToDictionaryAsync(product => product.Id, HttpContext.RequestAborted);
        if (products.Count != productIds.Length || quantities.Values.Any(quantity => quantity <= 0 || quantity > int.MaxValue))
            return BadRequest(new { error = "Giỏ hàng đã thay đổi. Hãy tải lại giỏ hàng." });

        decimal subtotal;
        try
        {
            subtotal = quantities.Aggregate(0m, (sum, pair) =>
                checked(sum + checked(products[pair.Key].Price * (int)pair.Value)));
        }
        catch (OverflowException)
        {
            return BadRequest(new { error = "Tổng tiền vượt giới hạn." });
        }

        var quote = await _discounts.QuoteAsync(code, subtotal, userId, HttpContext.RequestAborted);
        return quote.IsValid
            ? Json(new { discount = quote.DiscountAmount, total = quote.FinalAmount, code = quote.Code })
            : BadRequest(new { error = quote.Error });
    }

[HttpPost("dat-hang")]
[Authorize]
[ValidateAntiForgeryToken]
public async Task<IActionResult> PlaceOrder([Bind(Prefix = "")] CheckoutInputModel input)
{
    var cart = _cart.GetCart();
    if (!cart.Any()) return RedirectToAction(nameof(Index));

    if (!ModelState.IsValid)
        return View("Checkout", cart);

    var user = await _userManager.GetUserAsync(User);
    if (user == null) return Challenge();

    var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);

    await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    try
    {
        var order = new Order
        {
            CreatedByUserId = user.Id,
            MemberId = member?.Id,
            Status = OrderStatus.Pending,
            PaymentMethod = input.PaymentMethod,
            Note = input.Note,
            TotalAmount = 0,
            SubtotalAmount = 0,
            DiscountAmount = 0,
            Items = new List<OrderItem>()
        };
        var stockChanges = new List<(Product Product, int Before, int After)>();
        _db.Orders.Add(order);

        decimal total = 0;

        foreach (var item in cart.GroupBy(item => item.ProductId).Select(group => new CartItem
        {
            ProductId = group.Key,
            Quantity = group.Sum(item => item.Quantity)
        }))
        {
            // BẢO MẬT: Lấy lại sản phẩm và giá từ DB, KHÔNG tin tưởng Session
            var product = await _db.Products.FindAsync(item.ProductId);
            if (item.Quantity < 1)
                throw new InvalidOperationException("Số lượng sản phẩm không hợp lệ.");
            if (product == null)
                throw new InvalidOperationException($"Sản phẩm ID {item.ProductId} không còn tồn tại.");
            if (!product.IsActive)
                throw new InvalidOperationException($"Sản phẩm '{product.Name}' đã ngừng bán.");
            
            if (product.Stock < item.Quantity) 
                throw new Exception($"Sản phẩm '{product.Name}' chỉ còn {product.Stock} trong kho.");

            // Trừ kho
            var stockBefore = product.Stock;
            product.Stock -= item.Quantity;
            stockChanges.Add((product, stockBefore, product.Stock));

            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price, // Lấy giá từ DB
                Quantity = item.Quantity
            });
            
            total += (product.Price * item.Quantity);
        }

        order.SubtotalAmount = total;
        order.TotalAmount = total;
        var discount = await _discounts.ReserveAsync(
            input.DiscountCode, order, member?.Id, user.Id, HttpContext.RequestAborted);
        if (!discount.IsValid)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = discount.Error;
            return RedirectToAction(nameof(Checkout));
        }

        await _db.SaveChangesAsync();
        _db.InventoryMovements.AddRange(stockChanges.Select(change => _inventory.CreateMovement(
            change.Product,
            InventoryMovementType.Outbound,
            change.Before,
            change.After,
            $"Đặt hàng web #{order.Id}",
            $"order:{order.Id}:sale:product:{change.Product.Id}",
            user.Id,
            user.Email ?? user.UserName)));
        await _db.SaveChangesAsync();
        
        await transaction.CommitAsync();
        _cart.ClearCart();
        
        TempData["Success"] = "Đặt hàng thành công! Vui lòng chờ CLB liên hệ giao hàng.";
        return RedirectToAction(nameof(MyOrders));
    }
    catch (DbUpdateConcurrencyException)
    {
        await transaction.RollbackAsync();
        TempData["Error"] = "Sản phẩm vừa hết hàng hoặc đã thay đổi, vui lòng thử lại";
        return RedirectToAction(nameof(Cart));
    }
    catch (Exception ex)
    {
        await transaction.RollbackAsync();
        TempData["Error"] = "Lỗi đặt hàng: " + ex.Message;
        return RedirectToAction(nameof(Cart));
    }
}
    [HttpGet("don-cua-toi")]
    [Authorize]
    public async Task<IActionResult> MyOrders()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var orders = await _db.Orders
            .Include(o => o.Items)
            .Where(o => o.CreatedByUserId == user.Id)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        return View(orders);
    }

    [HttpPost("huy-don/{id}")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelOrder(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var result = await OrderStatusService.UpdateStatusAsync(
            _db, id, OrderStatus.Cancelled, user.Id, OrderStatus.Pending);
        switch (result)
        {
            case OrderStatusUpdateResult.NotFound:
                return NotFound();
            case OrderStatusUpdateResult.Updated:
                await _auditService.LogAsync("UpdateStatus", "Order", id.ToString(), "Hội viên hủy đơn hàng.");
                TempData["Success"] = "Đã hủy đơn hàng và hoàn lại tồn kho.";
                break;
            case OrderStatusUpdateResult.AlreadyCancelled:
                TempData["Error"] = "Đơn hàng đã được hủy trước đó.";
                break;
            case OrderStatusUpdateResult.StockConflict:
                TempData["Error"] = "Tồn kho vừa được cập nhật bởi thao tác khác. Vui lòng thử hủy lại.";
                break;
            default:
                TempData["Error"] = "Chỉ có thể hủy đơn hàng đang chờ xử lý.";
                break;
        }

        return RedirectToAction(nameof(MyOrders));
    }
}
