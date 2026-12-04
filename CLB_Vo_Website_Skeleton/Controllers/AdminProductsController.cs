using CLBVo.Data;
using CLBVo.Filters;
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

    public AdminProductsController(AppDbContext db, CloudinaryService cloudinary)
    {
        _db = db;
        _cloudinary = cloudinary;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? keyword, int? categoryId)
    {
        var query = _db.Products.Include(p => p.Category).AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(p => p.Name.Contains(keyword));

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        var products = await query.OrderByDescending(p => p.Id).ToListAsync();
        
        ViewBag.Categories = await _db.ProductCategories.OrderBy(c => c.SortOrder).ToListAsync();
        ViewBag.Keyword = keyword;
        ViewBag.CategoryId = categoryId;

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

        _db.Products.Add(model);
        await _db.SaveChangesAsync();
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
        existing.CategoryId = model.CategoryId;
        existing.Price = model.Price;
        existing.Stock = model.Stock;
        existing.Description = model.Description;
        existing.IsActive = model.IsActive;

        if (imageFile != null && imageFile.Length > 0)
        {
            await _cloudinary.DeleteAsync(existing.ImageUrl);
            var newUrl = await _cloudinary.UploadAsync(imageFile, "clb-vo/products");
            if (!string.IsNullOrEmpty(newUrl)) existing.ImageUrl = newUrl;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật sản phẩm.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("delete/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return NotFound();

        // Kiểm tra xem sản phẩm đã có trong đơn hàng nào chưa
        var inOrders = await _db.OrderItems.AnyAsync(oi => oi.ProductId == id);
        if (inOrders)
        {
            TempData["Error"] = "Không thể xóa sản phẩm này vì đã có trong lịch sử đơn hàng. Hãy chuyển sang trạng thái 'Ngừng bán'.";
            return RedirectToAction(nameof(Index));
        }

        await _cloudinary.DeleteAsync(product.ImageUrl);
        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa sản phẩm.";
        return RedirectToAction(nameof(Index));
    }
}