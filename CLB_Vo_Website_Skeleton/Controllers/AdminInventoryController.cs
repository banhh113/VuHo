using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("inventory-management")]
[Route("admin/inventory")]
public sealed class AdminInventoryController : Controller
{
    private readonly AppDbContext _db;
    private readonly InventoryLedgerService _inventory;
    private readonly IAuditService _audit;

    public AdminInventoryController(AppDbContext db, InventoryLedgerService inventory, IAuditService audit)
    {
        _db = db;
        _inventory = inventory;
        _audit = audit;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? keyword, int? productId, int page = 1)
    {
        var products = await _db.Products.AsNoTracking()
            .OrderBy(product => product.Name)
            .ToListAsync(HttpContext.RequestAborted);
        var query = _db.InventoryMovements.AsNoTracking().AsQueryable();
        if (productId.HasValue) query = query.Where(movement => movement.ProductId == productId.Value);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var search = keyword.Trim();
            query = query.Where(movement => movement.ProductName.Contains(search) || movement.Reason.Contains(search));
        }

        var movements = await PagedList<InventoryMovement>.CreateAsync(
            query.OrderByDescending(movement => movement.CreatedAt).ThenByDescending(movement => movement.Id),
            page, 25, HttpContext.RequestAborted);
        ViewBag.ProductOptions = new SelectList(products, "Id", "Name", productId);
        ViewBag.Page = movements.Page;
        ViewBag.TotalPages = movements.TotalPages;
        ViewBag.Keyword = keyword;
        ViewBag.ProductId = productId;
        return View(new InventoryIndexViewModel
        {
            Products = products,
            Movements = movements,
            Keyword = keyword,
            ProductId = productId
        });
    }

    [HttpPost("adjust")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Adjust(InventoryAdjustmentInputModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Thông tin điều chỉnh không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _inventory.AdjustAsync(
            model.ProductId,
            model.Type,
            model.QuantityDelta,
            model.UnitCost,
            model.SupplierName,
            model.Reason,
            User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
            User.Identity?.Name,
            HttpContext.RequestAborted);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        await _audit.LogAsync("AdjustStock", "Product", model.ProductId.ToString(),
            $"Điều chỉnh tồn kho {model.QuantityDelta:+#;-#;0}; lý do: {model.Reason.Trim()}.");
        TempData["Success"] = "Đã ghi nhận giao dịch kho.";
        return RedirectToAction(nameof(Index));
    }
}
