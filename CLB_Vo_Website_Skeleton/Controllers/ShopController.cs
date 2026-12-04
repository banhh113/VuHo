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

    public ShopController(AppDbContext db, CartService cart, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _cart = cart;
        _userManager = userManager;
    }

    [HttpGet("")]
    [AllowAnonymous]
    public async Task<IActionResult> Index(string? category, string? keyword)
    {
        var query = _db.Products.Include(p => p.Category).Where(p => p.IsActive).AsQueryable();

        if (!string.IsNullOrEmpty(category))
            query = query.Where(p => p.Category!.Name == category);

        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(p => p.Name.Contains(keyword));

        var products = await query.OrderByDescending(p => p.Id).ToListAsync();
        
        ViewBag.Categories = await _db.ProductCategories.Where(c => c.IsActive).OrderBy(c => c.SortOrder).ToListAsync();
        ViewBag.CurrentCategory = category;
        ViewBag.Keyword = keyword;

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
    public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
    {
        var product = await _db.Products.FindAsync(productId);
        if (product == null || !product.IsActive) return NotFound();

        var cart = _cart.GetCart();
        var item = cart.FirstOrDefault(c => c.ProductId == productId);

        if (item != null)
            item.Quantity += quantity;
        else
            cart.Add(new CartItem { ProductId = product.Id, ProductName = product.Name, ImageUrl = product.ImageUrl, UnitPrice = product.Price, Quantity = quantity });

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
    public IActionResult UpdateCart(int productId, int quantity)
    {
        var cart = _cart.GetCart();
        var item = cart.FirstOrDefault(c => c.ProductId == productId);
        if (item != null)
        {
            if (quantity > 0) item.Quantity = quantity;
            else cart.Remove(item);
            _cart.SaveCart(cart);
        }
        return RedirectToAction(nameof(Cart));
    }

    [HttpPost("xoa-khoi-gio")]
    [Authorize]
    public IActionResult RemoveFromCart(int productId)
    {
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

   // Tìm đến hàm PlaceOrder và thay thế bằng đoạn này:
[HttpPost("dat-hang")]
[Authorize]
[ValidateAntiForgeryToken]
public async Task<IActionResult> PlaceOrder(string paymentMethod, string? note)
{
    var cart = _cart.GetCart();
    if (!cart.Any()) return RedirectToAction(nameof(Index));

    var user = await _userManager.GetUserAsync(User);
    if (user == null) return Challenge();

    var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);

    using var transaction = await _db.Database.BeginTransactionAsync();
    try
    {
        var order = new Order
        {
            CreatedByUserId = user.Id,
            MemberId = member?.Id,
            Status = OrderStatus.Pending,
            PaymentMethod = paymentMethod ?? "Cash",
            Note = note,
            TotalAmount = 0,
            Items = new List<OrderItem>()
        };

        decimal total = 0;

        foreach (var item in cart)
        {
            // BẢO MẬT: Lấy lại sản phẩm và giá từ DB, KHÔNG tin tưởng Session
            var product = await _db.Products.FindAsync(item.ProductId);
            if (product == null || !product.IsActive) 
                throw new Exception($"Sản phẩm '{item.ProductName}' đã ngừng bán.");
            
            if (product.Stock < item.Quantity) 
                throw new Exception($"Sản phẩm '{product.Name}' chỉ còn {product.Stock} trong kho.");

            // Trừ kho
            product.Stock -= item.Quantity;

            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price, // Lấy giá từ DB
                Quantity = item.Quantity
            });
            
            total += (product.Price * item.Quantity);
        }

        order.TotalAmount = total;
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        
        await transaction.CommitAsync();
        _cart.ClearCart();
        
        TempData["Success"] = "Đặt hàng thành công! Vui lòng chờ CLB liên hệ giao hàng.";
        return RedirectToAction(nameof(MyOrders));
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

        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.CreatedByUserId == user.Id);
        if (order == null) return NotFound();

        if (order.Status == OrderStatus.Pending)
        {
            order.Status = OrderStatus.Cancelled;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Đã hủy đơn hàng.";
        }
        else
        {
            TempData["Error"] = "Chỉ có thể hủy đơn hàng đang chờ xử lý.";
        }

        return RedirectToAction(nameof(MyOrders));
    }
}