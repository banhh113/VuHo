using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("training-management")]
[Route("admin/martial-arts")]
public class AdminMartialArtsController : Controller
{
    private readonly AppDbContext _db;
    public AdminMartialArtsController(AppDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var list = await _db.MartialArts
            .OrderBy(a => a.SortOrder)
            .ThenBy(a => a.Id)
            .ToListAsync();
        return View(list);
    }

    [HttpGet("create")]
    public IActionResult Create() => View(new MartialArt());

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MartialArt model)
    {
        if (!ModelState.IsValid) return View(model);

        model.Name = model.Name?.Trim() ?? "";
        model.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();

        _db.MartialArts.Add(model);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã thêm bộ môn.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("edit/{id}")]
    public async Task<IActionResult> Edit(int id)
    {
        var art = await _db.MartialArts.FindAsync(id);
        if (art == null) return NotFound();
        return View(art);
    }

    [HttpPost("edit/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MartialArt model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid) return View(model);

        var art = await _db.MartialArts.FindAsync(id);
        if (art == null) return NotFound();

        art.Name = model.Name?.Trim() ?? "";
        art.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        art.SortOrder = model.SortOrder;
        art.AllowTrial = model.AllowTrial;
        art.IsActive = model.IsActive;

        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật bộ môn.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("delete/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var art = await _db.MartialArts.FindAsync(id);
        if (art == null) return NotFound();

        // Không chặn xóa: Registration chỉ lưu tên bộ môn dạng snapshot,
        // không có khóa ngoại nên xóa bộ môn không ảnh hưởng đăng ký cũ.
        _db.MartialArts.Remove(art);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa bộ môn.";
        return RedirectToAction(nameof(Index));
    }
}
