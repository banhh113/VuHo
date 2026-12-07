using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("registrations")]
[Route("admin/registrations")]
public class AdminRegistrationsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IEmailService _emailService;
    private readonly INotificationService _notificationService;
    private readonly IAuditService _auditService;

    public AdminRegistrationsController(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        IEmailService emailService,
        INotificationService notificationService,
        IAuditService auditService)
    {
        _db = db;
        _userManager = userManager;
        _emailService = emailService;
        _notificationService = notificationService;
        _auditService = auditService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? status, string? keyword, DateTime? fromDate, DateTime? toDate, int page = 1)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(userId))
            await _notificationService.MarkUrlAsReadAsync(userId, AdminNotificationUrls.Registrations, HttpContext.RequestAborted);

        var query = _db.Registrations.AsNoTracking().AsQueryable();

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

        var list = await PagedList<Registration>.CreateAsync(
            query.OrderByDescending(r => r.CreatedAt), page, 10, HttpContext.RequestAborted);

        ViewBag.StatusFilter = status;
        ViewBag.Keyword = keyword;
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");

        ViewBag.CountNew = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.New);
        ViewBag.CountContacting = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Contacting);
        ViewBag.CountConfirmed = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Confirmed);
        ViewBag.CountJoined = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Joined);
        ViewBag.CountArchived = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Archived);
        ViewBag.TotalRegistrations = await _db.Registrations.CountAsync();
        ViewBag.Page = list.Page;
        ViewBag.TotalPages = list.TotalPages;
        ViewBag.TotalCount = list.TotalCount;

        return View(list);
    }

    [HttpGet("detail/{id}")]
    public async Task<IActionResult> Detail(int id)
    {
        var reg = await _db.Registrations.FindAsync(id);
        if (reg == null) return NotFound();

        int? convertedMemberId = reg.ConvertedMemberId;
        if (reg.Status == RegistrationStatus.Joined)
        {
            if (convertedMemberId.HasValue
                && !await _db.Members.AnyAsync(member => member.Id == convertedMemberId.Value))
                convertedMemberId = null;

            if (!convertedMemberId.HasValue)
            {
                var email = reg.Email?.Trim();
                if (string.IsNullOrEmpty(email) || !email.Contains('@'))
                {
                    var safePhone = (reg.Phone ?? "").Replace(" ", "").Replace(".", "").Replace("-", "");
                    email = $"{safePhone}@vuhoclb.vn";
                }

                var normalizedEmail = email.ToUpperInvariant();
                var matchingMemberIds = await (
                    from member in _db.Members.AsNoTracking()
                    join user in _db.Users.AsNoTracking() on member.UserId equals user.Id
                    where user.NormalizedEmail == normalizedEmail
                    select member.Id)
                    .Take(2)
                    .ToListAsync();

                if (matchingMemberIds.Count == 1)
                    convertedMemberId = matchingMemberIds[0];
            }
        }

        ViewData["ConvertedMemberId"] = convertedMemberId;
        return View(reg);
    }

    [HttpPost("approve-member/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveMember(int id, string? gender)
    {
        var reg = await _db.Registrations.FindAsync(id);
        if (reg == null) return NotFound();
        if (reg.Status == RegistrationStatus.Joined) return BadRequest("Khách hàng này đã được chuyển đổi thành hội viên.");
        if (gender is not ("Nam" or "Nữ"))
        {
            TempData["Error"] = "Vui lòng chọn giới tính Nam hoặc Nữ trước khi tạo tài khoản.";
            return RedirectToAction(nameof(Detail), new { id });
        }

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
            Phone = reg.Phone,
            DateOfBirth = reg.DateOfBirth,
            Gender = gender,
            GuardianName = reg.GuardianName,
            GuardianPhone = reg.GuardianPhone,
            JoinDate = TimeHelper.NowVN().Date,
            Category = "Boxing", // Mặc định, HLV sẽ phân lớp sau
            Role = "Võ sinh",
            Description = $"Kinh nghiệm: {reg.Experience ?? "Chưa có"}. Lời nhắn: {reg.Message}",
            Level = "Cơ bản"
        };
        _db.Members.Add(newMember);
        await _db.SaveChangesAsync(); // Lưu để lấy newMember.Id

        var registrationConsents = await _db.ConsentRecords
            .AsNoTracking()
            .Where(consent => consent.RegistrationId == reg.Id)
            .ToListAsync();
        foreach (var consent in registrationConsents)
        {
            _db.ConsentRecords.Add(new ConsentRecord
            {
                Type = consent.Type,
                PolicyVersion = consent.PolicyVersion,
                AcceptedAt = consent.AcceptedAt,
                AcceptedByName = consent.AcceptedByName,
                Ip = consent.Ip,
                UserId = user.Id,
                MemberId = newMember.Id,
                TransferredFromConsentRecordId = consent.Id
            });
        }

        // Cập nhật trạng thái Registration
        reg.Gender = gender;
        reg.Status = RegistrationStatus.Joined;
        reg.UpdatedAt = TimeHelper.NowVN();
        reg.ConvertedMemberId = newMember.Id; // Lưu lại ID hội viên
        reg.HandledBy = User.Identity?.Name?.Split('@')[0] ?? "Admin";
        
        reg.AdminNote += $"\n[{TimeHelper.NowVN():dd/MM/yyyy}] Đã chuyển đổi thành Hội viên. Tài khoản: {email}";
        
        await _db.SaveChangesAsync();
        await _auditService.LogAsync(
            "RegistrationApproved",
            "Registration",
            reg.Id.ToString(),
            $"Đã tạo hồ sơ hội viên #{newMember.Id} và chuyển liên kết các bản ghi đồng ý.");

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

        var shouldSendTrialConfirmation = status == RegistrationStatus.Confirmed
            && (reg.Status != RegistrationStatus.Confirmed
                || (trialDate.HasValue && reg.TrialDate != trialDate));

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
        if (shouldSendTrialConfirmation && !string.IsNullOrWhiteSpace(reg.Email))
        {
            var trialDateText = reg.TrialDate.HasValue
                ? reg.TrialDate.Value.ToString("dd/MM/yyyy")
                : "CLB sẽ liên hệ để thống nhất";
            await _emailService.SendEmailAsync(
                reg.Email.Trim(),
                "Xác nhận lịch tập thử - CLB Vũ Hổ",
                $"Chào {reg.FullName},\n\n"
                + "CLB Vũ Hổ xác nhận đăng ký tập thử của bạn.\n"
                + $"Ngày tập thử dự kiến: {trialDateText}\n"
                + $"Mã đăng ký: {reg.RegistrationCode}\n\n"
                + "Nếu cần thay đổi lịch, vui lòng liên hệ trực tiếp với CLB.");
        }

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

        var hasConsentHistory = await _db.ConsentRecords.AnyAsync(consent => consent.RegistrationId == reg.Id);
        if (hasConsentHistory)
        {
            reg.Status = RegistrationStatus.Archived;
            reg.UpdatedAt = TimeHelper.NowVN();
        }
        else
        {
            _db.Registrations.Remove(reg);
        }
        await _db.SaveChangesAsync();
        await _auditService.LogAsync(
            hasConsentHistory ? "Archive" : "Delete",
            "Registration",
            reg.Id.ToString(),
            hasConsentHistory ? "Đã lưu trữ đăng ký để bảo toàn lịch sử đồng ý." : "Đã xóa đăng ký không có lịch sử đồng ý.");
        TempData["Success"] = hasConsentHistory ? "Đã lưu trữ đăng ký để bảo toàn lịch sử đồng ý." : "Đã xóa đăng ký.";
        return RedirectToAction(nameof(Index));
    }
}