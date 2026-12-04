using CLBVo.Data;
using CLBVo.Filters;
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
    public AdminPackagesController(AppDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var list = await _db.TrainingPackages.OrderBy(p => p.SortOrder).ToListAsync();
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
        TempData["Success"] = "Đã xóa gói tập.";
        return RedirectToAction(nameof(Index));
    }
}