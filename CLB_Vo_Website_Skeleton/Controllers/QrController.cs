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

        var state = await GetOrCreateActiveStateAsync();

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
        var state = await GetOrCreateActiveStateAsync();

        return Json(new { version = state.Nonce });
    }

    [HttpPost("attendance-code")]
    [RequireRolePermission("check-in")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegenerateAttendanceCode()
    {
        var state = await GetOrCreateActiveStateAsync(tracked: true);

        state.Nonce = QrHelper.GenerateAttendanceNonce();
        await _db.SaveChangesAsync(HttpContext.RequestAborted);

        return Json(new { success = true });
    }

    // Trang quét camera cho HLV/Admin/Staff: dùng camera điện thoại để quét
    // mã đang hiển thị ở quầy rồi điểm danh thay cho võ sinh.
    // (Trang /portal/my-qr chỉ dành cho võ sinh có hồ sơ Member.)
    [HttpGet("scan-camera")]
    [RequireRolePermission("check-in")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ScanCamera()
    {
        return View();
    }

    // Roster của lớp HLV phụ trách để điểm danh tay khi không quét được mã.
    [HttpGet("class-roster")]
    [RequireRolePermission("check-in")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ClassRoster(int classId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        // Admin/Staff có quyền check-in quét được mọi võ sinh; HLV thuần
        // chỉ xem võ sinh trong lớp mình phụ trách (kiểm tra CoachUserId
        // ngay bên dưới). KHÔNG đòi hồ sơ Member — tài khoản HLV tạo từ
        // Quản lý tài khoản có thể chưa có hồ sơ.
        bool isAdmin = User.IsInRole("Admin") || User.IsInRole("Staff");

        var enrollments = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .Where(e => e.ClassId == classId && e.Status == "Active")
            .ToListAsync(HttpContext.RequestAborted);

        if (!isAdmin)
        {
            var assigned = await _db.ClassSchedules.AsNoTracking()
                .AnyAsync(s => s.Id == classId && s.CoachUserId == user.Id, HttpContext.RequestAborted);
            if (!assigned)
                return Json(new { success = false, message = "Bạn không phụ trách lớp này." });
        }

        var today = TimeHelper.NowVN().Date;
        var presentIds = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.CheckInTime >= today && a.CheckInTime < today.AddDays(1))
            .Select(a => a.MemberId)
            .Distinct()
            .ToListAsync(HttpContext.RequestAborted);
        var presentSet = presentIds.ToHashSet();

        return Json(new
        {
            success = true,
            students = enrollments.Select(e => new
            {
                memberId = e.MemberId,
                fullName = e.Member?.FullName ?? "",
                presentToday = presentSet.Contains(e.MemberId)
            })
        });
    }

    // Điểm danh tay cho võ sinh trong lớp HLV phụ trách (chống trùng trong ngày).
    [HttpPost("manual-check-in")]
    [RequireRolePermission("check-in")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManualCheckIn([FromBody] int memberId)
    {
        var secret = _config["JwtSecret"];
        if (string.IsNullOrWhiteSpace(secret))
            return Json(new { success = false, message = "Lỗi cấu hình máy chủ." });

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        // Admin/Staff có quyền check-in quét được mọi võ sinh; HLV thuần
        // chỉ quét võ sinh trong lớp mình phụ trách (kiểm tra CoachUserId).
        // KHÔNG đòi hồ sơ Member — tài khoản HLV tạo từ Quản lý tài khoản
        // có thể chưa có hồ sơ; quyền được suy từ role + lớp phụ trách.
        bool isAdmin = User.IsInRole("Admin") || User.IsInRole("Staff");

        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == memberId, HttpContext.RequestAborted);
        if (member == null)
            return Json(new { success = false, message = "Không tìm thấy võ sinh." });

        if (!isAdmin)
        {

            var assigned = await _db.ClassEnrollments.AsNoTracking()
                .AnyAsync(e => e.MemberId == memberId && e.Status == "Active"
                    && _db.ClassSchedules.Any(s => s.Id == e.ClassId && s.CoachUserId == user.Id),
                    HttpContext.RequestAborted);
            if (!assigned)
                return Json(new { success = false, message = "Võ sinh không thuộc lớp bạn phụ trách." });
        }

        var today = TimeHelper.NowVN().Date;
        var existing = await _db.AttendanceRecords.AsNoTracking()
            .FirstOrDefaultAsync(a => a.MemberId == memberId
                && a.CheckInTime >= today && a.CheckInTime < today.AddDays(1), HttpContext.RequestAborted);
        if (existing != null)
            return Json(new { success = false, message = $"{member.FullName} đã điểm danh hôm nay lúc {existing.CheckInTime:HH:mm}." });

        var activeSub = await _db.MemberSubscriptions
            .Include(s => s.Package)
            .Where(s => s.MemberId == memberId
                && s.Status == SubscriptionStatus.Active
                && s.StartDate <= today)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);
        if (activeSub == null)
            return Json(new { success = false, message = $"{member.FullName} chưa có gói tập nào đang hoạt động." });
        if (activeSub.EndDate.Date < today)
            return Json(new { success = false, message = $"{member.FullName} gói tập '{activeSub.Package?.Name}' đã hết hạn vào ngày {activeSub.EndDate:dd/MM/yyyy}." });
        if (activeSub.RemainingSessions <= 0)
            return Json(new { success = false, message = $"{member.FullName} đã hết số buổi." });

        activeSub.RemainingSessions -= 1;
        if (activeSub.RemainingSessions == 0)
            activeSub.Status = SubscriptionStatus.Expired;

        var enrolledClassId = await _db.ClassEnrollments.AsNoTracking()
            .Where(e => e.MemberId == memberId && e.Status == "Active")
            .Select(e => (int?)e.ClassId)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);

        _db.AttendanceRecords.Add(new AttendanceRecord
        {
            MemberId = memberId,
            MemberSubscriptionId = activeSub.Id,
            ClassId = enrolledClassId,
            CheckInTime = TimeHelper.NowVN(),
            Note = "Điểm danh tay bởi HLV/Admin."
        });

        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        return Json(new { success = true, message = $"Đã điểm danh {member.FullName}. Còn lại: {activeSub.RemainingSessions} buổi." });
    }

    // HLV/Admin/Staff quét mã ở quầy để điểm danh THAY cho võ sinh.
    // Endpoint học viên (/qr/check-in) chỉ điểm danh chính chủ tài khoản
    // (member-portal) nên không dùng được ở đây — HLV sẽ bị 403 hoặc
    // (Admin) tự điểm danh nhầm vào chính mình. Endpoint này xác thực token
    // như cũ, nhận memberId của võ sinh được quét, kiểm tra võ sinh thuộc
    // lớp HLV phụ trách (Admin/Staff có check-in thì quét được mọi võ sinh),
    // rồi ghi nhận đúng luồng QR (trừ buổi, chống trùng trong ngày).
    [HttpPost("scan-check-in")]
    [RequireRolePermission("check-in")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ScanCheckIn([FromBody] ScanCheckInRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Token) || request.MemberId <= 0)
            return Json(new { success = false, message = "Dữ liệu điểm danh không hợp lệ. Hãy quét lại mã." });

        var secret = _config["JwtSecret"];
        if (string.IsNullOrWhiteSpace(secret))
            return Json(new { success = false, message = "Lỗi cấu hình máy chủ." });

        var state = await _db.AttendanceQrStates
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == ActiveAttendanceQrId, HttpContext.RequestAborted);
        if (state == null)
            return Json(new { success = false, message = "Mã điểm danh chưa được khởi tạo. Hãy báo Admin." });

        if (!QrHelper.ValidateAttendanceToken(request.Token, state.Nonce, secret))
            return Json(new { success = false, message = "Mã QR này đã được đổi hoặc không hợp lệ. Hãy quét mã mới trên màn hình CLB." });

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == request.MemberId, HttpContext.RequestAborted);
        if (member == null)
            return Json(new { success = false, message = "Không tìm thấy võ sinh." });

        var isAdmin = User.IsInRole("Admin") || User.IsInRole("Staff");
        if (!isAdmin)
        {
            var assigned = await _db.ClassEnrollments.AsNoTracking()
                .AnyAsync(e => e.MemberId == request.MemberId && e.Status == "Active"
                    && _db.ClassSchedules.Any(s => s.Id == e.ClassId && s.CoachUserId == user.Id),
                    HttpContext.RequestAborted);
            if (!assigned)
                return Json(new { success = false, message = "Võ sinh không thuộc lớp bạn phụ trách." });
        }

        var today = TimeHelper.NowVN().Date;
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var lockedMember = await _db.Members
                .FromSqlInterpolated($"SELECT * FROM [Members] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {member.Id}")
                .AsNoTracking()
                .FirstOrDefaultAsync(HttpContext.RequestAborted);
            if (lockedMember == null)
                return Json(new { success = false, message = "Không tìm thấy hồ sơ võ sinh." });

            var existing = await _db.AttendanceRecords.AsNoTracking()
                .FirstOrDefaultAsync(a => a.MemberId == member.Id
                    && a.CheckInTime >= today && a.CheckInTime < today.AddDays(1), HttpContext.RequestAborted);
            if (existing != null)
                return Json(new { success = false, message = $"{member.FullName} đã điểm danh hôm nay lúc {existing.CheckInTime:HH:mm}." });

            var activeSub = await _db.MemberSubscriptions
                .Include(s => s.Package)
                .Where(s => s.MemberId == member.Id
                    && s.Status == SubscriptionStatus.Active
                    && s.StartDate <= today)
                .OrderByDescending(s => s.EndDate)
                .FirstOrDefaultAsync(HttpContext.RequestAborted);
            if (activeSub == null)
                return Json(new { success = false, message = $"{member.FullName} chưa có gói tập nào đang hoạt động." });
            if (activeSub.EndDate.Date < today)
            {
                activeSub.Status = SubscriptionStatus.Expired;
                await _db.SaveChangesAsync(HttpContext.RequestAborted);
                await transaction.CommitAsync(HttpContext.RequestAborted);
                return Json(new { success = false, message = $"Gói tập '{activeSub.Package?.Name}' của {member.FullName} đã hết hạn vào ngày {activeSub.EndDate:dd/MM/yyyy}." });
            }
            if (activeSub.RemainingSessions <= 0)
                return Json(new { success = false, message = $"{member.FullName} đã hết số buổi." });

            activeSub.RemainingSessions -= 1;
            if (activeSub.RemainingSessions == 0)
                activeSub.Status = SubscriptionStatus.Expired;

            var enrolledClassId = await _db.ClassEnrollments.AsNoTracking()
                .Where(e => e.MemberId == member.Id && e.Status == "Active")
                .Select(e => (int?)e.ClassId)
                .FirstOrDefaultAsync(HttpContext.RequestAborted);

            _db.AttendanceRecords.Add(new AttendanceRecord
            {
                MemberId = member.Id,
                MemberSubscriptionId = activeSub.Id,
                ClassId = enrolledClassId,
                CheckInTime = TimeHelper.NowVN(),
                Note = $"Điểm danh QR (HLV quét thay). Gói: {activeSub.Package?.Name}"
            });
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            await transaction.CommitAsync(HttpContext.RequestAborted);
            return Json(new { success = true, message = $"Đã điểm danh {member.FullName}. Còn lại: {activeSub.RemainingSessions} buổi." });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            _logger.LogError(exception, "Không thể ghi nhận điểm danh QR thay cho MemberId {MemberId}.", member.Id);
            return Json(new { success = false, message = "Lỗi hệ thống khi ghi nhận điểm danh. Vui lòng thử lại." });
        }
    }

    public sealed class ScanCheckInRequest
    {
        public string Token { get; set; } = "";
        public int MemberId { get; set; }
    }

    private async Task<AttendanceQrState> GetOrCreateActiveStateAsync(bool tracked = false)
    {
        var query = _db.AttendanceQrStates.AsQueryable();
        if (!tracked) query = query.AsNoTracking();
        var state = await query.SingleOrDefaultAsync(item => item.Id == ActiveAttendanceQrId, HttpContext.RequestAborted);
        if (state != null) return state;

        try
        {
            var created = new AttendanceQrState
            {
                Id = ActiveAttendanceQrId,
                Nonce = QrHelper.GenerateAttendanceNonce()
            };
            _db.AttendanceQrStates.Add(created);
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            return created;
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            // tracked:true (đổi mã) phải lấy entity đã attach, nếu không sửa
            // Nonce sẽ không được SaveChanges lưu lại dù trả về success.
            var existing = tracked
                ? await _db.AttendanceQrStates
                    .SingleOrDefaultAsync(item => item.Id == ActiveAttendanceQrId, HttpContext.RequestAborted)
                : await _db.AttendanceQrStates.AsNoTracking()
                    .SingleOrDefaultAsync(item => item.Id == ActiveAttendanceQrId, HttpContext.RequestAborted);
            if (existing != null) return existing;
            throw;
        }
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