using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin")]
[Route("admin/discounts")]
public sealed class AdminDiscountsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public AdminDiscountsController(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var codes = await _db.DiscountCodes.AsNoTracking()
            .Include(code => code.Redemptions)
            .OrderByDescending(code => code.CreatedAt)
            .ToListAsync(HttpContext.RequestAborted);
        return View(codes);
    }

    [HttpGet("create")]
    public IActionResult Create() => View("Form", new DiscountCodeInputModel
    {
        StartsAt = TimeHelper.NowVN(),
        EndsAt = TimeHelper.NowVN().AddDays(7)
    });

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DiscountCodeInputModel model)
    {
        model.Code = model.Code.Trim().ToUpperInvariant();
        if (await _db.DiscountCodes.AnyAsync(code => code.Code == model.Code, HttpContext.RequestAborted))
            ModelState.AddModelError(nameof(model.Code), "Mã này đã tồn tại.");
        if (!ModelState.IsValid) return View("Form", model);

        var code = new DiscountCode
        {
            Code = model.Code,
            Name = model.Name.Trim(),
            Type = model.Type,
            Value = model.Value,
            MinimumOrderAmount = model.MinimumOrderAmount,
            MaximumDiscountAmount = model.MaximumDiscountAmount,
            StartsAt = model.StartsAt,
            EndsAt = model.EndsAt,
            TotalRedemptionLimit = model.TotalRedemptionLimit,
            PerMemberRedemptionLimit = model.PerMemberRedemptionLimit,
            IsActive = model.IsActive,
            CreatedByUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "",
            CreatedAt = TimeHelper.NowVN()
        };
        _db.DiscountCodes.Add(code);
        try
        {
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(nameof(model.Code), "Mã vừa được tạo ở một thao tác khác; hãy chọn mã khác.");
            return View("Form", model);
        }
        await _audit.LogAsync("Create", "DiscountCode", code.Id.ToString(), $"Tạo mã giảm giá {code.Code}.");
        TempData["Success"] = "Đã tạo mã giảm giá.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("edit/{id:int}")]
    public async Task<IActionResult> Edit(int id)
    {
        var code = await _db.DiscountCodes.Include(item => item.Redemptions)
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (code == null) return NotFound();
        if (code.Redemptions.Count > 0)
        {
            TempData["Error"] = "Mã đã có lịch sử sử dụng nên chỉ có thể tạm ngừng, không thể sửa điều kiện.";
            return RedirectToAction(nameof(Index));
        }
        return View("Form", DiscountCodeInputModel.FromEntity(code));
    }

    [HttpPost("edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DiscountCodeInputModel model)
    {
        if (id != model.Id) return NotFound();
        var code = await _db.DiscountCodes.Include(item => item.Redemptions)
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (code == null) return NotFound();
        if (code.Redemptions.Count > 0)
        {
            TempData["Error"] = "Mã đã có lịch sử sử dụng nên chỉ có thể tạm ngừng.";
            return RedirectToAction(nameof(Index));
        }

        model.Code = model.Code.Trim().ToUpperInvariant();
        if (await _db.DiscountCodes.AnyAsync(item => item.Id != id && item.Code == model.Code, HttpContext.RequestAborted))
            ModelState.AddModelError(nameof(model.Code), "Mã này đã tồn tại.");
        if (!ModelState.IsValid) return View("Form", model);

        code.Code = model.Code;
        code.Name = model.Name.Trim();
        code.Type = model.Type;
        code.Value = model.Value;
        code.MinimumOrderAmount = model.MinimumOrderAmount;
        code.MaximumDiscountAmount = model.MaximumDiscountAmount;
        code.StartsAt = model.StartsAt;
        code.EndsAt = model.EndsAt;
        code.TotalRedemptionLimit = model.TotalRedemptionLimit;
        code.PerMemberRedemptionLimit = model.PerMemberRedemptionLimit;
        code.IsActive = model.IsActive;
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await _audit.LogAsync("Update", "DiscountCode", code.Id.ToString(), $"Sửa mã giảm giá {code.Code}.");
        TempData["Success"] = "Đã cập nhật mã giảm giá.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("toggle/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id)
    {
        var code = await _db.DiscountCodes.FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (code == null) return NotFound();
        code.IsActive = !code.IsActive;
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await _audit.LogAsync(code.IsActive ? "Activate" : "Deactivate", "DiscountCode", code.Id.ToString(), "Đổi trạng thái mã giảm giá.");
        TempData["Success"] = code.IsActive ? "Đã bật mã giảm giá." : "Đã tạm ngừng mã giảm giá.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("delete/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var code = await _db.DiscountCodes.FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (code == null) return NotFound();
        if (await _db.DiscountRedemptions.AnyAsync(item => item.DiscountCodeId == id, HttpContext.RequestAborted))
        {
            TempData["Error"] = "Mã đã có lịch sử sử dụng; hãy tạm ngừng thay vì xóa để giữ lịch sử.";
            return RedirectToAction(nameof(Index));
        }

        _db.DiscountCodes.Remove(code);
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await _audit.LogAsync("Delete", "DiscountCode", id.ToString(), "Xóa mã giảm giá chưa sử dụng.");
        TempData["Success"] = "Đã xóa mã chưa sử dụng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> Usage(int id)
    {
        var code = await _db.DiscountCodes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (code == null) return NotFound();
        ViewBag.Code = code;
        var rows = await _db.DiscountRedemptions.AsNoTracking()
            .Include(item => item.Order)
            .Include(item => item.Member)
            .Where(item => item.DiscountCodeId == id)
            .OrderByDescending(item => item.ReservedAt)
            .ToListAsync(HttpContext.RequestAborted);
        return View(rows);
    }
}
