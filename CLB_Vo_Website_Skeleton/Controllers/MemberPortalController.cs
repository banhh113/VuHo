using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using CLBVo.Services;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("member-portal")]
[TypeFilter(typeof(RequireCurrentPoliciesFilter))]
[Route("portal")]
public class MemberPortalController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IAuditService _auditService;
    private readonly IConfiguration _configuration;

    public MemberPortalController(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        IAuditService auditService,
        IConfiguration configuration)
    {
        _db = db;
        _userManager = userManager;
        _auditService = auditService;
        _configuration = configuration;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);

        if (member == null)
            return NotFound("Không tìm thấy hồ sơ thành viên liên kết với tài khoản này.");

        ViewBag.IsHLV = User.IsInRole("HLV");
        ViewBag.AccountEmail = user.Email;
        ViewBag.AccountId = user.Id;

        return View(member);
    }

    [HttpGet("profile")]
    public async Task<IActionResult> EditProfile()
    {
        var member = await GetCurrentMemberAsync();
        if (member == null) return NotFound();
        var model = MemberProfileInputModel.FromMember(member);
        model.AcceptHealthDataProcessing = await _db.ConsentRecords.AnyAsync(consent =>
            consent.MemberId == member.Id
            && consent.ConsentType == ConsentTypes.DataProcessing
            && consent.PolicyVersion == PolicyVersionHelper.GetCurrent(_configuration));
        return View("EditProfile", model);
    }

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProfile([Bind(Prefix = "")] MemberProfileInputModel model)
    {
        var member = await GetCurrentMemberAsync();
        if (member == null) return NotFound();
        if (!ModelState.IsValid) return View("EditProfile", model);

        member.FullName = model.FullName.Trim();
        member.Phone = CleanPhone(model.Phone);
        member.DateOfBirth = model.DateOfBirth?.Date;
        member.Gender = model.Gender;
        member.Address = model.Address?.Trim();
        member.GuardianName = model.GuardianName?.Trim();
        member.GuardianPhone = CleanPhone(model.GuardianPhone);
        member.EmergencyContactName = model.EmergencyContactName?.Trim();
        member.EmergencyContactPhone = CleanPhone(model.EmergencyContactPhone);
        member.HealthNote = string.IsNullOrWhiteSpace(model.HealthNote) ? null : model.HealthNote.Trim();

        var policyVersion = PolicyVersionHelper.GetCurrent(_configuration);
        var hasCurrentHealthConsent = await _db.ConsentRecords.AnyAsync(consent =>
            consent.MemberId == member.Id
            && consent.ConsentType == ConsentTypes.DataProcessing
            && consent.PolicyVersion == policyVersion);
        if (!string.IsNullOrWhiteSpace(member.HealthNote) && !hasCurrentHealthConsent)
        {
            var userId = _userManager.GetUserId(User);
            _db.ConsentRecords.Add(new ConsentRecord
            {
                MemberId = member.Id,
                UserId = userId,
                Type = ConsentTypes.DataProcessing,
                PolicyVersion = policyVersion,
                AcceptedAt = TimeHelper.NowVN(),
                AcceptedByName = member.FullName,
                Ip = HttpContext.Connection.RemoteIpAddress?.ToString()
            });
        }

        await _db.SaveChangesAsync();
        await _auditService.LogAsync(
            "SelfUpdate",
            "Member",
            member.Id.ToString(),
            "Hội viên tự cập nhật hồ sơ cá nhân; không ghi giá trị thông tin sức khỏe vào nhật ký.");

        TempData["Success"] = "Đã cập nhật hồ sơ cá nhân.";
        return RedirectToAction(nameof(EditProfile));
    }

    [HttpGet("my-qr")]
    public IActionResult MyQr()
    {
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("booking")]
    public async Task<IActionResult> Booking(DateTime? date)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (member == null) return NotFound();

        var today = TimeHelper.NowVN().Date;
        var selectedDate = date?.Date ?? today;
        if (selectedDate < today)
        {
            TempData["Error"] = "Bạn chỉ có thể xem lịch tập từ hôm nay trở đi.";
            selectedDate = today;
        }

        var schedules = await _db.ClassSchedules
            .Where(schedule => schedule.IsActive && schedule.DayOfWeek == selectedDate.DayOfWeek)
            .OrderBy(schedule => schedule.StartTime)
            .ToListAsync();

        var scheduleIds = schedules.Select(schedule => schedule.Id).ToList();
        var bookings = scheduleIds.Count == 0
            ? new List<ClassBooking>()
            : await _db.ClassBookings
                .Include(booking => booking.Schedule)
                .Where(booking => scheduleIds.Contains(booking.ScheduleId)
                    && booking.BookingDate >= selectedDate
                    && booking.BookingDate < selectedDate.AddDays(1)
                    && booking.Status == BookingStatus.Booked)
                .ToListAsync();

        var bookedCounts = bookings
            .GroupBy(booking => booking.ScheduleId)
            .ToDictionary(group => group.Key, group => group.Count());
        var activeBookingIds = bookings
            .Where(booking => booking.MemberId == member.Id)
            .Select(booking => booking.ScheduleId)
            .ToHashSet();
        var memberBookings = await _db.ClassBookings
            .Include(booking => booking.Schedule)
            .Where(booking => booking.MemberId == member.Id
                && booking.BookingDate >= selectedDate
                && booking.BookingDate < selectedDate.AddDays(1)
                && booking.Status == BookingStatus.Booked)
            .OrderBy(booking => booking.Schedule!.StartTime)
            .ToListAsync();
        var hasActiveSubscription = await _db.MemberSubscriptions.AnyAsync(subscription =>
            subscription.MemberId == member.Id
            && subscription.Status == SubscriptionStatus.Active
            && subscription.RemainingSessions > 0
            && subscription.StartDate < selectedDate.AddDays(1)
            && subscription.EndDate >= selectedDate);

        var model = new MemberClassBookingViewModel
        {
            SelectedDate = selectedDate,
            HasActiveSubscription = hasActiveSubscription,
            Schedules = schedules.Select(schedule =>
            {
                var bookedCount = bookedCounts.TryGetValue(schedule.Id, out var count) ? count : 0;
                var isBooked = activeBookingIds.Contains(schedule.Id);
                return new ClassScheduleBookingOption
                {
                    Schedule = schedule,
                    BookedCount = bookedCount,
                    IsBookedByMember = isBooked,
                    CanBook = hasActiveSubscription
                        && !isBooked
                        && (!schedule.Capacity.HasValue || bookedCount < schedule.Capacity.Value)
                };
            }).ToList(),
            ActiveBookings = memberBookings
        };

        return View(model);
    }

    [HttpPost("booking")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BookClass(int scheduleId, DateTime bookingDate)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (member == null) return NotFound();

        var selectedDate = bookingDate.Date;
        if (selectedDate < TimeHelper.NowVN().Date)
        {
            TempData["Error"] = "Không thể đặt chỗ cho ngày đã qua.";
            return RedirectToAction(nameof(Booking), new { date = selectedDate.ToString("yyyy-MM-dd") });
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        // Lock the recurring schedule row so concurrent bookings for its sessions serialize.
        var schedule = await _db.ClassSchedules
            .FromSqlInterpolated($"SELECT * FROM [ClassSchedules] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {scheduleId}")
            .AsNoTracking()
            .FirstOrDefaultAsync();

        if (schedule == null || !schedule.IsActive || schedule.DayOfWeek != selectedDate.DayOfWeek)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Lịch tập không tồn tại hoặc không diễn ra vào ngày đã chọn.";
            return RedirectToAction(nameof(Booking), new { date = selectedDate.ToString("yyyy-MM-dd") });
        }

        var hasActiveSubscription = await _db.MemberSubscriptions.AnyAsync(subscription =>
            subscription.MemberId == member.Id
            && subscription.Status == SubscriptionStatus.Active
            && subscription.RemainingSessions > 0
            && subscription.StartDate < selectedDate.AddDays(1)
            && subscription.EndDate >= selectedDate);
        if (!hasActiveSubscription)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Bạn cần có gói tập đang hoạt động và còn buổi trong ngày đã chọn để đặt chỗ.";
            return RedirectToAction(nameof(Booking), new { date = selectedDate.ToString("yyyy-MM-dd") });
        }

        var alreadyBooked = await _db.ClassBookings.AnyAsync(booking =>
            booking.ScheduleId == schedule.Id
            && booking.MemberId == member.Id
            && booking.BookingDate >= selectedDate
            && booking.BookingDate < selectedDate.AddDays(1)
            && booking.Status == BookingStatus.Booked);
        if (alreadyBooked)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Bạn đã đặt chỗ cho lớp này vào ngày đã chọn.";
            return RedirectToAction(nameof(Booking), new { date = selectedDate.ToString("yyyy-MM-dd") });
        }

        var bookedCount = await _db.ClassBookings.CountAsync(booking =>
            booking.ScheduleId == schedule.Id
            && booking.BookingDate >= selectedDate
            && booking.BookingDate < selectedDate.AddDays(1)
            && booking.Status == BookingStatus.Booked);
        if (schedule.Capacity.HasValue && bookedCount >= schedule.Capacity.Value)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Lớp đã đủ chỗ. Vui lòng chọn lịch tập khác.";
            return RedirectToAction(nameof(Booking), new { date = selectedDate.ToString("yyyy-MM-dd") });
        }

        _db.ClassBookings.Add(new ClassBooking
        {
            ScheduleId = schedule.Id,
            MemberId = member.Id,
            BookingDate = selectedDate,
            Status = BookingStatus.Booked,
            CreatedAt = TimeHelper.NowVN()
        });
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["Success"] = "Đặt chỗ thành công.";
        return RedirectToAction(nameof(Booking), new { date = selectedDate.ToString("yyyy-MM-dd") });
    }

    [HttpPost("booking/{id:int}/cancel")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelBooking(int id, DateTime bookingDate)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (member == null) return NotFound();

        var booking = await _db.ClassBookings.FirstOrDefaultAsync(item =>
            item.Id == id && item.MemberId == member.Id && item.Status == BookingStatus.Booked);
        if (booking == null)
        {
            TempData["Error"] = "Không tìm thấy lượt đặt chỗ đang hoạt động của bạn.";
            return RedirectToAction(nameof(Booking), new { date = bookingDate.ToString("yyyy-MM-dd") });
        }

        booking.Status = BookingStatus.Cancelled;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã hủy đặt chỗ.";
        return RedirectToAction(nameof(Booking), new { date = booking.BookingDate.ToString("yyyy-MM-dd") });
    }

    // ==================== BẢO LƯU GÓI TẬP ====================

    [HttpGet("pause-request")]
    public async Task<IActionResult> RequestPause()
    {
        var user = await _userManager.GetUserAsync(User);
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user!.Id);
        if (member == null) return NotFound();

        // Lấy gói tập đang hoạt động
        var activeSub = await _db.MemberSubscriptions
            .Include(s => s.Package)
            .Where(s => s.MemberId == member.Id && s.Status == SubscriptionStatus.Active)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync();

        if (activeSub == null)
        {
            TempData["Error"] = "Bạn không có gói tập nào đang hoạt động để bảo lưu.";
            return RedirectToAction(nameof(Index));
        }

        // Kiểm tra xem đã có yêu cầu nào đang chờ duyệt chưa
        var pendingReq = await _db.PauseRequests.AnyAsync(p => p.MemberId == member.Id && p.Status == PauseStatus.Pending);
        if (pendingReq)
        {
            TempData["Error"] = "Bạn đã có một yêu cầu bảo lưu đang chờ xử lý.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.ActiveSub = activeSub;
        var today = TimeHelper.NowVN().Date;
        return View(new PauseRequestInputModel
        {
            SubscriptionId = activeSub.Id,
            StartDate = today,
            EndDate = today.AddDays(7)
        });
    }

    [HttpPost("pause-request")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestPause([Bind(Prefix = "")] PauseRequestInputModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (member == null) return NotFound();

        var activeSub = await _db.MemberSubscriptions
            .Include(subscription => subscription.Package)
            .FirstOrDefaultAsync(subscription =>
                subscription.Id == model.SubscriptionId
                && subscription.MemberId == member.Id
                && subscription.Status == SubscriptionStatus.Active);
        if (activeSub == null)
        {
            TempData["Error"] = "Không tìm thấy gói tập đang hoạt động để bảo lưu.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.ActiveSub = activeSub;
        if (!ModelState.IsValid)
            return View(model);

        var pendingRequest = await _db.PauseRequests.AnyAsync(request =>
            request.MemberId == member.Id && request.Status == PauseStatus.Pending);
        if (pendingRequest)
        {
            TempData["Error"] = "Bạn đã có một yêu cầu bảo lưu đang chờ xử lý.";
            return RedirectToAction(nameof(Index));
        }

        _db.PauseRequests.Add(new PauseRequest
        {
            MemberId = member.Id,
            MemberSubscriptionId = activeSub.Id,
            StartDate = model.StartDate.Date,
            EndDate = model.EndDate.Date,
            Reason = model.Reason.Trim()
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Đã gửi yêu cầu bảo lưu. Vui lòng chờ Admin duyệt.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<Member?> GetCurrentMemberAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return null;
        return await _db.Members.FirstOrDefaultAsync(member => member.UserId == user.Id);
    }

    private static string? CleanPhone(string? phone)
    {
        var clean = phone?.Replace(" ", "").Trim();
        return string.IsNullOrEmpty(clean) ? null : clean;
    }
}