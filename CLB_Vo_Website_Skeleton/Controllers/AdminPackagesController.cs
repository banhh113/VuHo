using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Services;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("training-management")]
[Route("admin/packages")]
public class AdminPackagesController : Controller
{
    private readonly AppDbContext _db;
    private readonly IAuditService _auditService;
    public AdminPackagesController(AppDbContext db, IAuditService auditService)
    {
        _db = db;
        _auditService = auditService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? keyword, int page = 1)
    {
        var query = _db.TrainingPackages.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(package => package.Name.Contains(keyword));
        var list = await PagedList<TrainingPackage>.CreateAsync(
            query.OrderBy(p => p.SortOrder), page, 10, HttpContext.RequestAborted);
        ViewBag.Keyword = keyword;
        ViewBag.Page = list.Page;
        ViewBag.TotalPages = list.TotalPages;
        ViewBag.TotalCount = list.TotalCount;
        return View(list);
    }

    [HttpGet("create")]
    public IActionResult Create() => View(new TrainingPackage());

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TrainingPackage model)
    {
        if (!ModelState.IsValid) return View(model);
        _db.TrainingPackages.Add(model);
        await _db.SaveChangesAsync();
        await _auditService.LogAsync("Create", "TrainingPackage", model.Id.ToString(), "Tạo gói tập.");
        TempData["Success"] = "Đã thêm gói tập.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("edit/{id}")]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await _db.TrainingPackages.FindAsync(id);
        if (model == null) return NotFound();
        return View(model);
    }

    [HttpPost("edit/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TrainingPackage model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid) return View(model);

        var existing = await _db.TrainingPackages.FindAsync(id);
        if (existing == null) return NotFound();

        existing.Name = model.Name;
        existing.SessionsPerWeek = model.SessionsPerWeek;
        existing.PricePerMonth = model.PricePerMonth;
        existing.Benefits = model.Benefits;
        existing.Bonus3Months = model.Bonus3Months;
        existing.Bonus6Months = model.Bonus6Months;
        existing.Bonus12Months = model.Bonus12Months;
        existing.IsActive = model.IsActive;
        existing.SortOrder = model.SortOrder;

        await _db.SaveChangesAsync();
        await _auditService.LogAsync("Update", "TrainingPackage", existing.Id.ToString(), "Cập nhật gói tập.");
        TempData["Success"] = "Đã cập nhật gói tập.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("delete/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var model = await _db.TrainingPackages.FindAsync(id);
        if (model == null) return NotFound();
        _db.TrainingPackages.Remove(model);
        await _db.SaveChangesAsync();
        await _auditService.LogAsync("Delete", "TrainingPackage", model.Id.ToString(), "Xóa gói tập.");
        TempData["Success"] = "Đã xóa gói tập.";
        return RedirectToAction(nameof(Index));
    }
}