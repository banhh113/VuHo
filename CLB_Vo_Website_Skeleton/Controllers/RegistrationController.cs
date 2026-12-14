using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using CLBVo.Services;
using CLBVo.Filters;

namespace CLBVo.Controllers;

[Route("dang-ky")]
[RequireCurrentPolicies]
public class RegistrationController : Controller
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notificationService;
    private readonly IEmailService _emailService;
    private readonly IAuditService _auditService;
    private readonly IConfiguration _configuration;

    public RegistrationController(
        AppDbContext db,
        INotificationService notificationService,
        IEmailService emailService,
        IAuditService auditService,
        IConfiguration configuration)
    {
        _db = db;
        _notificationService = notificationService;
        _emailService = emailService;
        _auditService = auditService;
        _configuration = configuration;
    }

    private const string CaptchaAnswerKey = "RegCaptchaAnswer";
    private const string CaptchaTimeKey = "RegCaptchaTime";

    // Danh sách cho 2 dropdown mới ở form đăng ký tập thử:
    // - Bộ môn: chỉ hiện mục đang bật (IsActive) + cho chọn tập thử (AllowTrial),
    //   lấy từ phần Quản lý bộ môn của Admin.
    // - Cơ sở: lấy từ phần Cơ sở của Admin, chỉ hiện cơ sở đang bật (IsActive).
    // Tên được lưu dạng chuỗi (snapshot) vào Registration nên sau này admin
    // đổi tên/xóa mục cũng không mất lịch sử đăng ký cũ.
    private async Task PopulateTrialPreferencesAsync()
    {
        ViewBag.MartialArts = await _db.MartialArts.AsNoTracking()
            .Where(a => a.IsActive && a.AllowTrial)
            .OrderBy(a => a.SortOrder)
            .ThenBy(a => a.Id)
            .ToListAsync();

        ViewBag.Clocations = await _db.ClubLocations.AsNoTracking()
            .Where(l => l.IsActive)
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Id)
            .ToListAsync();
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int? classId = null)
    {
        ViewBag.TimeSlots = await _db.TimeSlots
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.Id)
            .ToListAsync();
        await PopulateTrialPreferencesAsync();

        // Từ trang chủ: ?classId=... — chỉ preselect khi lớp còn hoạt động và
        // chưa đầy; classId không hợp lệ thì bỏ qua lặng lẽ, không đổi luồng đăng ký.
        if (classId.HasValue && classId.Value > 0)
        {
            var cls = await _db.ClassSchedules.AsNoTracking()
                .Where(c => c.Id == classId.Value && c.IsActive && c.Status == "Active")
                .Select(c => new
                {
                    c.Name,
                    c.ClassCode,
                    Enrolled = c.Enrollments.Count(e => e.Status == "Active"),
                    c.Capacity
                })
                .FirstOrDefaultAsync();
            if (cls != null && (!cls.Capacity.HasValue || cls.Enrolled < cls.Capacity.Value))
            {
                ViewBag.SelectedClassName = string.IsNullOrWhiteSpace(cls.ClassCode)
                    ? cls.Name
                    : $"{cls.ClassCode} — {cls.Name}";
            }
        }

        GenerateCaptcha();
        return View(new RegistrationInputModel());
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("RegistrationPolicy")] 
    public async Task<IActionResult> Index(RegistrationInputModel model, string? captchaAnswer, string? website)
    {
        if (!string.IsNullOrWhiteSpace(website))
            ModelState.AddModelError("", "Yêu cầu không hợp lệ. Vui lòng thử lại.");

        var timeStr = HttpContext.Session.GetString(CaptchaTimeKey);
        if (!string.IsNullOrEmpty(timeStr) &&
            DateTime.TryParse(timeStr, null, System.Globalization.DateTimeStyles.RoundtripKind, out var issuedAt))
        {
            var elapsed = (DateTime.UtcNow - issuedAt.ToUniversalTime()).TotalSeconds;
            if (elapsed < 1) ModelState.AddModelError("", "Vui lòng đợi vài giây rồi gửi lại.");
        }

        var expectedAnswer = HttpContext.Session.GetString(CaptchaAnswerKey);
        var userAnswer = captchaAnswer?.Trim() ?? "";

        if (string.IsNullOrEmpty(expectedAnswer))
            ModelState.AddModelError("", "Phiên làm việc đã hết hạn. Vui lòng tải lại trang.");
        else if (!string.Equals(userAnswer, expectedAnswer, StringComparison.Ordinal))
            ModelState.AddModelError("", "Kết quả phép tính không đúng. Vui lòng thử lại.");

        if (!ModelState.IsValid)
        {
            ViewBag.TimeSlots = await _db.TimeSlots
                .Where(t => t.IsActive)
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.Id)
                .ToListAsync();
            await PopulateTrialPreferencesAsync();
            GenerateCaptcha();
            return View(model);
        }

        // Chỉ chấp nhận bộ môn/cơ sở đang bật trong hệ thống: tránh khách
        // sửa tay gửi lên tên tùy ý hoặc tên của mục admin đã tắt/xóa.
        // Giá trị không hợp lệ thì bỏ qua lặng lẽ (không chặn đăng ký).
        var chosenMartialArt = await _db.MartialArts.AsNoTracking()
            .Where(a => a.IsActive && a.AllowTrial && a.Name == model.PreferredMartialArt)
            .Select(a => a.Name)
            .FirstOrDefaultAsync();
        var chosenLocation = await _db.ClubLocations.AsNoTracking()
            .Where(l => l.IsActive && l.Name == model.PreferredLocation)
            .Select(l => l.Name)
            .FirstOrDefaultAsync();

        // Chuẩn hóa Phone (bỏ khoảng trắng)
        var cleanPhone = model.Phone?.Replace(" ", "").Trim() ?? "";

        var reg = new Registration
        {
            FullName = model.FullName,
            Phone = cleanPhone,
            Email = model.Email,
            Age = CalculateAge(model.DateOfBirth!.Value),
            DateOfBirth = model.DateOfBirth!.Value.Date,
            Gender = model.Gender,
            GuardianName = model.GuardianName,
            GuardianPhone = CleanPhone(model.GuardianPhone),
            PreferredMartialArt = chosenMartialArt,
            PreferredLocation = chosenLocation,
            PreferredTime = model.PreferredTime,
            Experience = model.Experience,
            Message = model.Message,
            CreatedAt = TimeHelper.NowVN(),
            Status = RegistrationStatus.New,
            RegistrationCode = GenerateRegistrationCode()
        };

        _db.Registrations.Add(reg);
        var acceptedAt = TimeHelper.NowVN();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var policyVersion = PolicyVersionHelper.GetCurrent(_configuration);
        _db.ConsentRecords.AddRange(
            new ConsentRecord
            {
                Type = ConsentTypes.DataProcessing,
                PolicyVersion = policyVersion,
                Registration = reg,
                AcceptedAt = acceptedAt,
                AcceptedByName = reg.FullName,
                Ip = ipAddress
            },
            new ConsentRecord
            {
                Type = ConsentTypes.Waiver,
                PolicyVersion = policyVersion,
                Registration = reg,
                AcceptedAt = acceptedAt,
                AcceptedByName = reg.FullName,
                Ip = ipAddress
            });
        if (model.DateOfBirth!.Value.Date > TimeHelper.NowVN().Date.AddYears(-18))
        {
            _db.ConsentRecords.Add(new ConsentRecord
            {
                Type = ConsentTypes.Guardian,
                PolicyVersion = policyVersion,
                Registration = reg,
                AcceptedAt = acceptedAt,
                AcceptedByName = model.GuardianName!.Trim(),
                Ip = ipAddress
            });
        }
        await _db.SaveChangesAsync();
        await _auditService.LogAsync(
            "RegistrationSubmitted",
            "Registration",
            reg.Id.ToString(),
            $"Đã ghi nhận đồng ý dữ liệu và điều khoản phiên bản {policyVersion}.");

        var trialPreferenceText = "";
        if (!string.IsNullOrWhiteSpace(reg.PreferredMartialArt))
            trialPreferenceText += $" Bộ môn: {reg.PreferredMartialArt}.";
        if (!string.IsNullOrWhiteSpace(reg.PreferredLocation))
            trialPreferenceText += $" Cơ sở: {reg.PreferredLocation}.";

        await _notificationService.NotifyPermissionHoldersAsync(
            "registrations",
            "Yêu cầu tư vấn mới",
            $"Khách hàng {reg.FullName} (SĐT: {reg.Phone}) vừa gửi yêu cầu tư vấn/tập thử.{trialPreferenceText}",
            AdminNotificationUrls.Registrations,
            HttpContext.RequestAborted);

        if (!string.IsNullOrWhiteSpace(reg.Email))
        {
            await _emailService.SendEmailAsync(
                reg.Email.Trim(),
                "Xác nhận đăng ký tập thử - CLB Vũ Hổ",
                $"Chào {reg.FullName},\n\n"
                + "CLB Vũ Hổ đã nhận được đăng ký tập thử của bạn. Nhân viên sẽ liên hệ để tư vấn và sắp xếp lịch phù hợp.\n"
                + (!string.IsNullOrWhiteSpace(reg.PreferredMartialArt) ? $"Bộ môn tập thử: {reg.PreferredMartialArt}\n" : "")
                + (!string.IsNullOrWhiteSpace(reg.PreferredLocation) ? $"Cơ sở tập thử: {reg.PreferredLocation}\n" : "")
                + $"Mã đăng ký của bạn: {reg.RegistrationCode}\n\n"
                + "Cảm ơn bạn đã quan tâm đến CLB Vũ Hổ.");
        }

        HttpContext.Session.Remove(CaptchaAnswerKey);
        HttpContext.Session.Remove(CaptchaTimeKey);

        return RedirectToAction(nameof(ThankYou), new { code = reg.RegistrationCode });
    }

    [HttpGet("captcha")]
    public IActionResult RefreshCaptcha()
    {
        GenerateCaptcha();
        return Json(new { expr = ViewBag.CaptchaExpression });
    }

    [HttpGet("cam-on")]
    public IActionResult ThankYou(string? code)
    {
        ViewBag.RegistrationCode = code;
        return View();
    }

    [HttpGet("tra-cuu")]
    public IActionResult Lookup()
    {
        return View(new RegistrationLookupInputModel());
    }

    [HttpPost("tra-cuu")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("RegistrationPolicy")] 
    public async Task<IActionResult> Lookup([Bind(Prefix = "")] RegistrationLookupInputModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var cleanPhone = model.Phone.Trim().Replace(" ", "");
        var cleanCode = model.Code.Trim().ToUpperInvariant();

        var reg = await _db.Registrations
            .FirstOrDefaultAsync(r => r.Phone.Replace(" ", "") == cleanPhone && r.RegistrationCode == cleanCode);

        if (reg == null)
        {
            ModelState.AddModelError(string.Empty, "Không tìm thấy thông tin đăng ký phù hợp. Vui lòng kiểm tra lại SĐT và Mã.");
            return View(model);
        }

        return View("LookupResult", reg);
    }

    private void GenerateCaptcha()
    {
        var rng = Random.Shared;
        var a = rng.Next(1, 11);
        var b = rng.Next(1, 11);
        bool useSubtract = rng.Next(0, 10) < 3;
        int answer;
        string expr;

        if (useSubtract && a != b)
        {
            var big = Math.Max(a, b);
            var small = Math.Min(a, b);
            answer = big - small;
            expr = $"{big} − {small}";
        }
        else
        {
            answer = a + b;
            expr = $"{a} + {b}";
        }

        HttpContext.Session.SetString(CaptchaAnswerKey, answer.ToString());
        HttpContext.Session.SetString(CaptchaTimeKey, DateTime.UtcNow.ToString("o"));
        ViewBag.CaptchaExpression = expr;
    }

    private string GenerateRegistrationCode()
    {
        var randomPart = Guid.NewGuid().ToString("N").Substring(0, 6).ToUpper();
        return $"VH-{randomPart}";
    }

    private static string? CleanPhone(string? phone)
    {
        var clean = phone?.Replace(" ", "").Trim();
        return string.IsNullOrEmpty(clean) ? null : clean;
    }

    private static int CalculateAge(DateTime dateOfBirth)
    {
        var today = TimeHelper.NowVN().Date;
        var age = today.Year - dateOfBirth.Year;
        if (dateOfBirth.Date > today.AddYears(-age)) age--;
        return age;
    }
}
