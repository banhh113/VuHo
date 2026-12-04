using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("registrations")]
[Route("admin/registrations")]
public class AdminRegistrationsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public AdminRegistrationsController(AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? status, string? keyword, DateTime? fromDate, DateTime? toDate)
    {
        var query = _db.Registrations.AsQueryable();

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<RegistrationStatus>(status, out var st))
            query = query.Where(r => r.Status == st);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim();
            query = query.Where(r => r.FullName.Contains(kw) || r.Phone.Contains(kw) || (r.RegistrationCode != null && r.RegistrationCode.Contains(kw)));
        }

        if (fromDate.HasValue) query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
        {
            var endOfDay = toDate.Value.Date.AddDays(1).AddSeconds(-1);
            query = query.Where(r => r.CreatedAt <= endOfDay);
        }

        var list = await query.OrderByDescending(r => r.CreatedAt).ToListAsync();

        ViewBag.StatusFilter = status;
        ViewBag.Keyword = keyword;
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");

        ViewBag.CountNew = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.New);
        ViewBag.CountContacting = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Contacting);
        ViewBag.CountConfirmed = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Confirmed);
        ViewBag.CountJoined = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Joined);
        ViewBag.CountArchived = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Archived);
        ViewBag.TotalCount = await _db.Registrations.CountAsync();

        return View(list);
    }

    [HttpGet("detail/{id}")]
    public async Task<IActionResult> Detail(int id)
    {
        var reg = await _db.Registrations.FindAsync(id);
        if (reg == null) return NotFound();
        return View(reg);
    }

    [HttpPost("approve-member/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveMember(int id)
    {
        var reg = await _db.Registrations.FindAsync(id);
        if (reg == null) return NotFound();
        if (reg.Status == RegistrationStatus.Joined) return BadRequest("Khách hàng này đã được chuyển đổi thành hội viên.");

        // Chuẩn hóa email (nếu không có email, tạo email từ SĐT)
        var rawEmail = reg.Email?.Trim();
        string email;
        if (!string.IsNullOrEmpty(rawEmail) && rawEmail.Contains('@'))
            email = rawEmail;
        else
        {
            var safePhone = (reg.Phone ?? "").Replace(" ", "").Replace(".", "").Replace("-", "");
            email = $"{safePhone}@vuhoclb.vn";
        }

        string defaultPassword = PasswordHelper.GenerateRandomPassword();

        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await _userManager.CreateAsync(user, defaultPassword);

        if (!result.Succeeded)
        {
            var dup = result.Errors.Any(e => e.Code == "DuplicateEmail" || e.Code == "DuplicateUserName");
            TempData["Error"] = dup
                ? $"Tài khoản với email/sđt {email} đã tồn tại trên hệ thống!"
                : "Lỗi tạo tài khoản: " + string.Join(", ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Detail), new { id });
        }

        await _userManager.AddToRoleAsync(user, "Member");

        var newMember = new Member
        {
            FullName = reg.FullName,
            UserId = user.Id,
            Category = "Boxing", // Mặc định, HLV sẽ phân lớp sau
            Role = "Võ sinh",
            Description = $"Kinh nghiệm: {reg.Experience ?? "Chưa có"}. Lời nhắn: {reg.Message}",
            Level = "Cơ bản"
        };
        _db.Members.Add(newMember);
        await _db.SaveChangesAsync(); // Lưu để lấy newMember.Id

        // Cập nhật trạng thái Registration
        reg.Status = RegistrationStatus.Joined;
        reg.UpdatedAt = TimeHelper.NowVN();
        reg.ConvertedMemberId = newMember.Id; // Lưu lại ID hội viên
        reg.HandledBy = User.Identity?.Name?.Split('@')[0] ?? "Admin";
        
        reg.AdminNote += $"\n[{TimeHelper.NowVN():dd/MM/yyyy}] Đã chuyển đổi thành Hội viên. Tài khoản: {email}";
        
        await _db.SaveChangesAsync();

        Console.WriteLine($"[INFO] ApproveMember: {email} | Pass: {defaultPassword}");
        TempData["Success"] = $"Thành công! Đã tạo tài khoản: {email}. Mật khẩu: {defaultPassword}";

        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost("update-status/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, RegistrationStatus status, DateTime? trialDate)
    {
        var reg = await _db.Registrations.FindAsync(id);
        if (reg == null) return NotFound();
        if (reg.Status == RegistrationStatus.Joined) return BadRequest("Không thể đổi trạng thái khi đã là Hội viên.");

        reg.Status = status;
        reg.UpdatedAt = TimeHelper.NowVN();
        reg.HandledBy = User.Identity?.Name?.Split('@')[0] ?? "Staff";

        if (status == RegistrationStatus.Contacting && !reg.ContactedAt.HasValue) 
            reg.ContactedAt = TimeHelper.NowVN();
        
        if (status == RegistrationStatus.Confirmed) 
            reg.ConfirmedAt = TimeHelper.NowVN();
        
        if (trialDate.HasValue) 
            reg.TrialDate = trialDate;

        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật trạng thái và nhân viên phụ trách.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost("save-trial-date/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTrialDate(int id, DateTime? trialDate)
    {
        var reg = await _db.Registrations.FindAsync(id);
        if (reg == null) return NotFound();

        reg.TrialDate = trialDate;
        reg.UpdatedAt = TimeHelper.NowVN();

        await _db.SaveChangesAsync();

        TempData["Success"] = trialDate.HasValue
            ? $"Đã lưu ngày tập thử: {trialDate.Value:dd/MM/yyyy}"
            : "Đã xóa ngày tập thử.";

        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost("save-note/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNote(int id, string? adminNote)
    {
        var reg = await _db.Registrations.FindAsync(id);
        if (reg == null) return NotFound();

        reg.AdminNote = adminNote ?? "";
        reg.UpdatedAt = TimeHelper.NowVN();
        reg.HandledBy = User.Identity?.Name?.Split('@')[0] ?? "Staff";

        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã lưu ghi chú.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost("delete/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var reg = await _db.Registrations.FindAsync(id);
        if (reg == null) return NotFound();

        _db.Registrations.Remove(reg);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa đăng ký.";
        return RedirectToAction(nameof(Index));
    }
}