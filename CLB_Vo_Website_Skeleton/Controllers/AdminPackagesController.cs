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
        ValidatePackageInput(model);
        if (!ModelState.IsValid) return View(model);
        model.Name = model.Name.Trim();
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
        ValidatePackageInput(model);
        if (!ModelState.IsValid) return View(model);

        var existing = await _db.TrainingPackages.FindAsync(id);
        if (existing == null) return NotFound();

        existing.Name = model.Name.Trim();
        existing.SessionsPerWeek = model.SessionsPerWeek;
        // AUD đợt 11 (đợt 2): trường SỐ phải được lưu — trước đây Edit bỏ qua
        // SessionsPerWeekCount làm ô số trên giao diện không có tác dụng.
        existing.SessionsPerWeekCount = model.SessionsPerWeekCount;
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

        // Không xóa cứng gói đã có giao dịch/lịch sử: chuyển sang ngừng kinh doanh
        // (IsActive=false) để lịch sử thanh toán, đăng ký và gói của võ sinh cũ còn nguyên.
        var hasHistory = await _db.PackagePayments.AnyAsync(p => p.PackageId == id, HttpContext.RequestAborted)
            || await _db.MemberSubscriptions.AnyAsync(s => s.PackageId == id, HttpContext.RequestAborted);
        if (hasHistory)
        {
            model.IsActive = false;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            await _auditService.LogAsync("Deactivate", "TrainingPackage", model.Id.ToString(),
                "Ngừng kinh doanh gói (đã có lịch sử giao dịch nên không xóa cứng).");
            TempData["Success"] = $"Gói “{model.Name}” đã ngừng kinh doanh (không còn bán mới). Lịch sử giao dịch vẫn được giữ nguyên.";
            return RedirectToAction(nameof(Index));
        }

        _db.TrainingPackages.Remove(model);
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("Delete", "TrainingPackage", model.Id.ToString(), "Xóa gói tập (chưa có giao dịch nào).");
        TempData["Success"] = "Đã xóa gói tập.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Validation cứng ngoài attribute: tên không rỗng sau khi Trim, giá &gt; 0, số buổi (nếu nhập) 1–7.</summary>
    private void ValidatePackageInput(TrainingPackage model)
    {
        if (string.IsNullOrWhiteSpace(model.Name))
            ModelState.AddModelError(nameof(model.Name), "Tên gói không được để trống.");
        if (model.PricePerMonth <= 0)
            ModelState.AddModelError(nameof(model.PricePerMonth), "Giá gói phải lớn hơn 0.");
        if (model.SessionsPerWeekCount is < 1 or > 7)
            ModelState.AddModelError(nameof(model.SessionsPerWeekCount), "Số buổi mỗi tuần phải từ 1 đến 7.");
    }
}