using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("shop-management")]
[Route("admin/products")]
public class AdminProductsController : Controller
{
    private readonly AppDbContext _db;
    private readonly CloudinaryService _cloudinary;
    private readonly IAuditService _auditService;

    public AdminProductsController(AppDbContext db, CloudinaryService cloudinary, IAuditService auditService)
    {
        _db = db;
        _cloudinary = cloudinary;
        _auditService = auditService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? keyword, int? categoryId, int page = 1)
    {
        var query = _db.Products.AsNoTracking().Include(p => p.Category).AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(p => p.Name.Contains(keyword));

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        var products = await PagedList<Product>.CreateAsync(
            query.OrderByDescending(p => p.Id), page, 10, HttpContext.RequestAborted);
        
        ViewBag.Categories = await _db.ProductCategories.OrderBy(c => c.SortOrder).ToListAsync();
        ViewBag.Keyword = keyword;
        ViewBag.CategoryId = categoryId;
        ViewBag.Page = products.Page;
        ViewBag.TotalPages = products.TotalPages;
        ViewBag.TotalCount = products.TotalCount;

        return View(products);
    }

    [HttpGet("create")]
    public async Task<IActionResult> Create()
    {
        ViewBag.Categories = new SelectList(await _db.ProductCategories.Where(c => c.IsActive).ToListAsync(), "Id", "Name");
        return View(new Product());
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Product model, IFormFile? imageFile)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Categories = new SelectList(await _db.ProductCategories.ToListAsync(), "Id", "Name");
            return View(model);
        }

        if (imageFile != null && imageFile.Length > 0)
        {
            model.ImageUrl = await _cloudinary.UploadAsync(imageFile, "clb-vo/products");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
        _db.Products.Add(model);
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        _db.InventoryMovements.Add(new InventoryMovement
        {
            ProductId = model.Id,
            ProductName = model.Name,
            Type = InventoryMovementType.Opening,
            QuantityDelta = model.Stock,
            QuantityBefore = 0,
            QuantityAfter = model.Stock,
            Reason = "Số tồn ban đầu khi tạo sản phẩm.",
            ReferenceKey = $"product:create:{model.Id}",
            CreatedByUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
            CreatedByName = User.Identity?.Name,
            CreatedAt = TimeHelper.NowVN()
        });
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("Create", "Product", model.Id.ToString(), "Tạo sản phẩm.");
        TempData["Success"] = "Đã thêm sản phẩm.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("edit/{id}")]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await _db.Products.FindAsync(id);
        if (model == null) return NotFound();
        
        ViewBag.Categories = new SelectList(await _db.ProductCategories.ToListAsync(), "Id", "Name", model.CategoryId);
        return View(model);
    }

    [HttpPost("edit/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Product model, IFormFile? imageFile)
    {
        if (id != model.Id) return NotFound();

        if (!ModelState.IsValid)
        {
            ViewBag.Categories = new SelectList(await _db.ProductCategories.ToListAsync(), "Id", "Name", model.CategoryId);
            return View(model);
        }

        var existing = await _db.Products.FindAsync(id);
        if (existing == null) return NotFound();

        existing.Name = model.Name;
        existing.UnitName = model.UnitName.Trim();
        existing.MinimumStock = model.MinimumStock;
        existing.CategoryId = model.CategoryId;
        existing.Price = model.Price;
        existing.Description = model.Description;
        existing.IsActive = model.IsActive;

        if (imageFile != null && imageFile.Length > 0)
        {
            await _cloudinary.DeleteAsync(existing.ImageUrl);
            var newUrl = await _cloudinary.UploadAsync(imageFile, "clb-vo/products");
            if (!string.IsNullOrEmpty(newUrl)) existing.ImageUrl = newUrl;
        }

        await _db.SaveChangesAsync();
        await _auditService.LogAsync("Update", "Product", existing.Id.ToString(), "Cập nhật sản phẩm.");
        TempData["Success"] = "Đã cập nhật sản phẩm.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("delete/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return NotFound();

        product.IsDeleted = true;
        product.DeletedAt = TimeHelper.NowVN();
        await _db.SaveChangesAsync();
        await _auditService.LogAsync("SoftDelete", "Product", product.Id.ToString(), "Đưa sản phẩm vào thùng rác.");
        TempData["Success"] = "Đã chuyển sản phẩm vào thùng rác. Lịch sử đơn hàng được giữ nguyên.";
        return RedirectToAction(nameof(Index));
    }
}
