using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin")]
[Route("admin/trash")]
public class AdminTrashController : Controller
{
    private readonly AppDbContext _db;
    private readonly IAuditService _auditService;

    public AdminTrashController(AppDbContext db, IAuditService auditService)
    {
        _db = db;
        _auditService = auditService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var model = new TrashViewModel
        {
            Members = await _db.Members.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(member => member.IsDeleted)
                .OrderByDescending(member => member.DeletedAt)
                .ToListAsync(HttpContext.RequestAborted),
            Products = await _db.Products.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(product => product.IsDeleted)
                .OrderByDescending(product => product.DeletedAt)
                .ToListAsync(HttpContext.RequestAborted)
        };
        return View(model);
    }

    [HttpPost("restore-member/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreMember(int id)
    {
        var member = await _db.Members.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Id == id && item.IsDeleted, HttpContext.RequestAborted);
        if (member == null) return NotFound();

        member.IsDeleted = false;
        member.DeletedAt = null;
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("Restore", "Member", member.Id.ToString(), "Khôi phục hội viên khỏi thùng rác.");
        TempData["Success"] = "Đã khôi phục hội viên.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("restore-product/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreProduct(int id)
    {
        var product = await _db.Products.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Id == id && item.IsDeleted, HttpContext.RequestAborted);
        if (product == null) return NotFound();

        product.IsDeleted = false;
        product.DeletedAt = null;
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("Restore", "Product", product.Id.ToString(), "Khôi phục sản phẩm khỏi thùng rác.");
        TempData["Success"] = "Đã khôi phục sản phẩm.";
        return RedirectToAction(nameof(Index));
    }
}
