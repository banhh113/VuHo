using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace CLBVo.Controllers;

[Authorize]
[Route("qr")]
public class QrController : Controller
{
    private const string ActiveAttendanceQrId = "active";
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IConfiguration _config;
    private readonly ILogger<QrController> _logger;

    public QrController(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        IConfiguration config,
        ILogger<QrController> logger)
    {
        _db = db;
        _userManager = userManager;
        _config = config;
        _logger = logger;
    }

    [HttpGet("scan")]
    [RequireRolePermission("check-in")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Scan()
    {
        return View();
    }

    [HttpGet("attendance-code")]
    [RequireRolePermission("check-in")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> AttendanceCode()
    {
        var secret = _config["JwtSecret"];
        if (string.IsNullOrWhiteSpace(secret))
            return StatusCode(500, new { message = "Lỗi cấu hình máy chủ." });

        var state = await _db.AttendanceQrStates
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == ActiveAttendanceQrId);
        if (state == null)
            return StatusCode(503, new { message = "Cần áp dụng migration tạo mã QR điểm danh." });

        var token = QrHelper.GenerateAttendanceToken(state.Nonce, secret);
        var checkInUrl = Url.Action(
            nameof(CheckIn),
            "Qr",
            values: null,
            protocol: Request.Scheme,
            host: Request.Host.Value);

        if (string.IsNullOrWhiteSpace(checkInUrl))
            return StatusCode(500, new { message = "Không thể tạo địa chỉ điểm danh." });

        var url = $"{checkInUrl}#token={Uri.EscapeDataString(token)}";
        return Json(new
        {
            image = QrHelper.GenerateQrBase64(url),
            version = state.Nonce
        });
    }

    [HttpGet("attendance-code-version")]
    [RequireRolePermission("check-in")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> AttendanceCodeVersion()
    {
        var state = await _db.AttendanceQrStates
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == ActiveAttendanceQrId);
        if (state == null)
            return StatusCode(503, new { message = "Cần áp dụng migration tạo mã QR điểm danh." });

        return Json(new { version = state.Nonce });
    }

    [HttpPost("attendance-code")]
    [RequireRolePermission("check-in")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegenerateAttendanceCode()
    {
        var state = await _db.AttendanceQrStates
            .SingleOrDefaultAsync(item => item.Id == ActiveAttendanceQrId);
        if (state == null)
            return StatusCode(503, new { message = "Cần áp dụng migration tạo mã QR điểm danh." });

        state.Nonce = QrHelper.GenerateAttendanceNonce();
        await _db.SaveChangesAsync(HttpContext.RequestAborted);

        return Json(new { success = true });
    }

    [AllowAnonymous]
    [HttpGet("check-in")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult CheckIn()
    {
        return View();
    }

    [HttpPost("check-in")]
    [RequireRolePermission("member-portal")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessCheckIn([FromBody] string token)
    {
        var secret = _config["JwtSecret"];
        if (string.IsNullOrWhiteSpace(secret))
            return Json(new { success = false, message = "Lỗi cấu hình máy chủ." });

        var state = await _db.AttendanceQrStates
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == ActiveAttendanceQrId);
        if (state == null)
            return Json(new { success = false, message = "Mã điểm danh chưa được khởi tạo. Hãy báo Admin." });

        if (!QrHelper.ValidateAttendanceToken(token, state.Nonce, secret))
        {
            return Json(new { success = false, message = "Mã QR này đã được đổi hoặc không hợp lệ. Hãy quét mã mới trên màn hình CLB." });
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(item => item.UserId == user.Id);
        if (member == null)
            return Json(new { success = false, message = "Tài khoản này chưa được liên kết với hồ sơ võ sinh." });

        var today = TimeHelper.NowVN().Date;
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var lockedMember = await _db.Members
                .FromSqlInterpolated($"SELECT * FROM [Members] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {member.Id}")
                .AsNoTracking()
                .FirstOrDefaultAsync();

            if (lockedMember == null)
                return Json(new { success = false, message = "Không tìm thấy hồ sơ võ sinh." });

            var existing = await _db.AttendanceRecords
                .FirstOrDefaultAsync(record => record.MemberId == member.Id
                    && record.CheckInTime >= today
                    && record.CheckInTime < today.AddDays(1));

            if (existing != null)
                return Json(new { success = false, message = $"{member.FullName} đã điểm danh hôm nay lúc {existing.CheckInTime:HH:mm}." });

            // AUD-07: gói gia hạn nối tiếp có StartDate tương lai (Status vẫn Active)
            // KHÔNG được chọn để trừ buổi — chỉ gói đã bắt đầu mới hiệu lực.
            var activeSub = await _db.MemberSubscriptions
                .Include(subscription => subscription.Package)
                .Where(subscription => subscription.MemberId == member.Id
                    && subscription.Status == SubscriptionStatus.Active
                    && subscription.StartDate <= today)
                .OrderByDescending(subscription => subscription.EndDate)
                .FirstOrDefaultAsync();

            if (activeSub == null)
                return Json(new { success = false, message = $"{member.FullName} chưa có gói tập nào đang hoạt động." });

            if (activeSub.EndDate.Date < today)
            {
                activeSub.Status = SubscriptionStatus.Expired;
                await _db.SaveChangesAsync();
                await transaction.CommitAsync();
                return Json(new { success = false, message = $"Gói tập '{activeSub.Package?.Name}' của {member.FullName} đã hết hạn vào ngày {activeSub.EndDate:dd/MM/yyyy}." });
            }

            if (activeSub.RemainingSessions <= 0)
                return Json(new { success = false, message = $"Gói tập '{activeSub.Package?.Name}' của {member.FullName} đã hết số buổi." });

            activeSub.RemainingSessions -= 1;
            if (activeSub.RemainingSessions == 0)
                activeSub.Status = SubscriptionStatus.Expired;

            // Gắn lớp võ sinh đang thuộc (chỉ thống kê theo lớp) — không đổi quy tắc trừ buổi/gói.
            var enrolledClassId = await _db.ClassEnrollments.AsNoTracking()
                .Where(e => e.MemberId == member.Id && e.Status == "Active")
                .Select(e => (int?)e.ClassId)
                .FirstOrDefaultAsync();

            _db.AttendanceRecords.Add(new AttendanceRecord
            {
                MemberId = member.Id,
                MemberSubscriptionId = activeSub.Id,
                ClassId = enrolledClassId,
                CheckInTime = TimeHelper.NowVN(),
                Note = $"Điểm danh QR. Gói: {activeSub.Package?.Name}"
            });

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            return Json(new
            {
                success = true,
                message = $"Điểm danh thành công cho {member.FullName}. Còn lại: {activeSub.RemainingSessions} buổi."
            });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await transaction.RollbackAsync();
            _logger.LogError(exception, "Không thể ghi nhận điểm danh QR cho MemberId {MemberId}.", member.Id);
            return Json(new { success = false, message = "Lỗi hệ thống khi ghi nhận điểm danh. Vui lòng thử lại." });
        }
    }
}