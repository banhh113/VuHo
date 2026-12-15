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
[RequireCurrentPolicies]
[Route("portal")]
public class MemberPortalController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IAuditService _auditService;
    private readonly IConfiguration _configuration;
    private readonly CloudinaryService _cloudinary;

    public MemberPortalController(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        IAuditService auditService,
        IConfiguration configuration,
        CloudinaryService cloudinary)
    {
        _db = db;
        _userManager = userManager;
        _auditService = auditService;
        _configuration = configuration;
        _cloudinary = cloudinary;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);

        if (member == null)
            return NotFound("Không tìm thấy hồ sơ thành viên liên kết với tài khoản này.");

        ViewBag.IsHLV = (User.IsInRole("Coach") || User.IsInRole("Staff"))
            && (member.Category == "HLV" || member.Category == "Trợ giảng");
        ViewBag.AccountEmail = user.Email;
        ViewBag.AccountId = user.Id;
        if (!ViewBag.IsHLV)
        {
            ViewBag.PauseHistory = await _db.PauseRequests.AsNoTracking()
                .Where(request => request.MemberId == member.Id)
                .OrderByDescending(request => request.CreatedAt)
                .Take(10)
                .ToListAsync(HttpContext.RequestAborted);
            ViewBag.TransferHistory = await _db.SubscriptionTransferRequests.AsNoTracking()
                .Where(request => request.FromMemberId == member.Id || request.ToMemberId == member.Id)
                .OrderByDescending(request => request.CreatedAt)
                .Take(10)
                .ToListAsync(HttpContext.RequestAborted);
        }

        var today = TimeHelper.NowVN().Date;
        var sub = await _db.MemberSubscriptions.AsNoTracking()
            .Include(s => s.Package)
            .Where(s => s.MemberId == member.Id && s.Status != SubscriptionStatus.Cancelled && s.EndDate >= today)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);
        ViewBag.ActiveSubscription = sub != null && sub.Status == SubscriptionStatus.Active ? sub : null;
        ViewBag.LatestSubscription = sub;
        var now = TimeHelper.NowVN();
        var upcomingBookingsRaw = await _db.ClassBookings.AsNoTracking()
            .Include(b => b.Schedule)
            .Where(b => b.MemberId == member.Id && b.Status == BookingStatus.Booked && b.BookingDate >= now.Date)
            .OrderBy(b => b.BookingDate)
            .Take(50)
            .ToListAsync(HttpContext.RequestAborted);
        // Sắp xếp trong bộ nhớ: TimeSpan không ORDER BY được ở tầng DB (SQLite trong test).
        ViewBag.UpcomingBookings = upcomingBookingsRaw
            .OrderBy(b => b.BookingDate).ThenBy(b => b.Schedule!.StartTime)
            .Take(5)
            .ToList();
        ViewBag.RecentAttendance = await _db.AttendanceRecords.AsNoTracking()
            .OrderByDescending(a => a.CheckInTime)
            .Where(a => a.MemberId == member.Id)
            .Take(5)
            .ToListAsync(HttpContext.RequestAborted);
        ViewBag.DaysLeft = sub != null && sub.Status == SubscriptionStatus.Active ? (sub.EndDate.Date - today).Days : 0;

        // Lớp học của tôi: võ sinh chỉ xem lớp của chính mình (Active enrollment), không tự đổi lớp.
        var myEnrollment = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.ClassSchedule)
            .ThenInclude(c => c!.ClubLocation)
            .FirstOrDefaultAsync(e => e.MemberId == member.Id && e.Status == "Active", HttpContext.RequestAborted);
        ViewBag.MyEnrollment = myEnrollment;
        ViewBag.MyClassAttendanceCount = myEnrollment != null
            ? await _db.AttendanceRecords.AsNoTracking()
                .CountAsync(a => a.MemberId == member.Id && a.ClassId == myEnrollment.ClassId, HttpContext.RequestAborted)
            : 0;

        // Thông báo chưa đọc của tôi (chỉ đếm — không đánh dấu đã đọc như trang /notifications).
        ViewBag.UnreadNotificationCount = await _db.Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == user.Id && !n.IsRead, HttpContext.RequestAborted);

        // Thành tích thi đấu do Admin ghi cho tôi (TournamentResult gắn MemberId).
        ViewBag.MyAchievements = await _db.TournamentResults.AsNoTracking()
            .Include(r => r.Tournament)
            .Where(r => r.MemberId == member.Id)
            .OrderByDescending(r => r.Tournament!.Year)
            .ThenByDescending(r => r.Id)
            .ToListAsync(HttpContext.RequestAborted);

        // Đăng ký tập thử cũ của tôi (tra theo SĐT/email của hồ sơ/tài khoản đang đăng nhập).
        // Chuẩn hoá SĐT trước (NormalizePhone) rồi giãn biến thể 0/+84/84 — giống luồng
        // chuyển nhượng — để cả hồ sơ dạng +84… lẫn 0… đều tra được đăng ký đã lưu mọi dạng.
        var myPhoneVariants = string.IsNullOrWhiteSpace(member.Phone)
            ? Array.Empty<string>()
            : PhoneVariants(NormalizePhone(member.Phone));
        ViewBag.MyTrials = await _db.Registrations.AsNoTracking()
            .Where(r => (myPhoneVariants.Length > 0 && myPhoneVariants.Contains(r.Phone.Replace(" ", "")))
                || (user.Email != null && r.Email == user.Email))
            .OrderByDescending(r => r.CreatedAt)
            .Take(5)
            .ToListAsync(HttpContext.RequestAborted);

        // Các gói tập đang mở bán để hội viên gia hạn/mua ngay trong Portal.
        ViewBag.Packages = await _db.TrainingPackages.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Id)
            .ToListAsync(HttpContext.RequestAborted);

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
        ViewBag.AvatarUrl = member.AvatarUrl;
        return View("EditProfile", model);
    }

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProfile([Bind(Prefix = "")] MemberProfileInputModel model, IFormFile? avatar)
    {
        var member = await GetCurrentMemberAsync();
        if (member == null) return NotFound();
        if (!ModelState.IsValid) return View("EditProfile", model);

        if (avatar != null && avatar.Length > 0)
        {
            var ext = Path.GetExtension(avatar.FileName).ToLowerInvariant();
            if (avatar.Length > 5 * 1024 * 1024 || (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".webp"))
            {
                ModelState.AddModelError("", "Ảnh đại diện phải là JPG/PNG/WebP và tối đa 5MB.");
                ViewBag.AvatarUrl = member.AvatarUrl;
                return View("EditProfile", model);
            }
            var url = await _cloudinary.UploadAsync(avatar, "members");
            if (!string.IsNullOrEmpty(url)) member.AvatarUrl = url;
        }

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
    public async Task<IActionResult> MyQr()
    {
        var member = await GetCurrentMemberAsync();
        if (member == null) return NotFound();

        var today = TimeHelper.NowVN().Date;
        ViewBag.TodayAttendance = await _db.AttendanceRecords.AsNoTracking()
            .FirstOrDefaultAsync(a => a.MemberId == member.Id
                && a.CheckInTime >= today
                && a.CheckInTime < today.AddDays(1), HttpContext.RequestAborted);
        ViewBag.AttendanceHistory = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.MemberId == member.Id)
            .OrderByDescending(a => a.CheckInTime)
            .Take(10)
            .ToListAsync(HttpContext.RequestAborted);
        ViewBag.Member = member;
        return View();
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

        var schedulesRaw = await _db.ClassSchedules
            .Include(schedule => schedule.MonthOverrides)
            .Where(schedule => schedule.IsActive)
            .ToListAsync();
        // Chỉ buổi học THẬT vào ngày này (mẫu ngày hằng tháng + ngoại lệ tháng;
        // lớp cũ chưa có mẫu ngày vẫn theo thứ như trước).
        schedulesRaw = schedulesRaw.Where(schedule =>
            !string.IsNullOrWhiteSpace(schedule.MonthDayPattern)
                ? ClassScheduleDates.HasSessionOn(schedule, selectedDate, schedule.MonthOverrides)
                : schedule.DayOfWeek == selectedDate.DayOfWeek).ToList();
        // Sắp xếp trong bộ nhớ: TimeSpan không ORDER BY được ở tầng DB (SQLite trong test).
        var schedules = schedulesRaw.OrderBy(schedule => schedule.StartTime).ToList();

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
        var memberBookingsRaw = await _db.ClassBookings
            .Include(booking => booking.Schedule)
            .Where(booking => booking.MemberId == member.Id
                && booking.BookingDate >= selectedDate
                && booking.BookingDate < selectedDate.AddDays(1)
                && booking.Status == BookingStatus.Booked)
            .ToListAsync();
        // Sắp xếp trong bộ nhớ: TimeSpan không ORDER BY được ở tầng DB (SQLite trong test).
        var memberBookings = memberBookingsRaw.OrderBy(booking => booking.Schedule!.StartTime).ToList();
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
            .Include(s => s.MonthOverrides)
            .FirstOrDefaultAsync();

        var hasSessionThatDay = schedule != null && schedule.IsActive
            && (!string.IsNullOrWhiteSpace(schedule.MonthDayPattern)
                ? ClassScheduleDates.HasSessionOn(schedule, selectedDate, schedule.MonthOverrides)
                : schedule.DayOfWeek == selectedDate.DayOfWeek);
        if (schedule == null || !hasSessionThatDay)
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

        var pendingTransfer = await _db.SubscriptionTransferRequests.AnyAsync(request =>
            request.FromMemberId == member.Id && request.Status == SubscriptionTransferStatus.Pending);
        if (pendingTransfer)
        {
            TempData["Error"] = "Bạn đang có yêu cầu chuyển nhượng chờ xử lý nên chưa thể gửi yêu cầu bảo lưu.";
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
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, HttpContext.RequestAborted);
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (member == null) { await transaction.RollbackAsync(); return NotFound(); }

        var activeSub = await _db.MemberSubscriptions
            .Include(subscription => subscription.Package)
            .FirstOrDefaultAsync(subscription =>
                subscription.Id == model.SubscriptionId
                && subscription.MemberId == member.Id
                && subscription.Status == SubscriptionStatus.Active);
        if (activeSub == null)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Không tìm thấy gói tập đang hoạt động để bảo lưu.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.ActiveSub = activeSub;
        if (!ModelState.IsValid)
        {
            await transaction.RollbackAsync();
            return View(model);
        }

        if (model.EndDate.Date > activeSub.EndDate.Date)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.EndDate), "Thời gian bảo lưu phải nằm trong thời hạn gói tập hiện tại.");
            return View(model);
        }

        var pendingRequest = await _db.PauseRequests.AnyAsync(request =>
            request.MemberId == member.Id && request.Status == PauseStatus.Pending);
        var pendingTransfer = await _db.SubscriptionTransferRequests.AnyAsync(request =>
            request.SubscriptionId == activeSub.Id && request.Status == SubscriptionTransferStatus.Pending);
        if (pendingRequest || pendingTransfer)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = pendingRequest
                ? "Bạn đã có một yêu cầu bảo lưu đang chờ xử lý."
                : "Gói đang có yêu cầu chuyển nhượng chờ xử lý nên chưa thể bảo lưu.";
            return RedirectToAction(nameof(Index));
        }

        var pauseRequest = new PauseRequest
        {
            MemberId = member.Id,
            MemberSubscriptionId = activeSub.Id,
            StartDate = model.StartDate.Date,
            EndDate = model.EndDate.Date,
            Reason = model.Reason.Trim()
        };
        _db.PauseRequests.Add(pauseRequest);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        await _auditService.LogAsync("RequestPause", "PauseRequest", pauseRequest.Id.ToString(),
            $"Hội viên gửi yêu cầu bảo lưu từ {model.StartDate:dd/MM/yyyy} đến {model.EndDate:dd/MM/yyyy}.");

        TempData["Success"] = "Đã gửi yêu cầu bảo lưu. Vui lòng chờ Admin duyệt.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("transfer-request")]
    [Authorize(Roles = "Member")]
    public async Task<IActionResult> RequestTransfer()
    {
        var member = await GetCurrentMemberAsync();
        if (member == null) return NotFound();
        await PopulateTransferOptionsAsync(member.Id);
        return View(new SubscriptionTransferInputModel());
    }

    [HttpPost("transfer-request")]
    [Authorize(Roles = "Member")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestTransfer(SubscriptionTransferInputModel model)
    {
        var member = await GetCurrentMemberAsync();
        if (member == null) return NotFound();

        if (!ModelState.IsValid)
        {
            await PopulateTransferOptionsAsync(member.Id);
            return View(model);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var today = TimeHelper.NowVN().Date;
        var subscription = await _db.MemberSubscriptions
            .Include(item => item.Package)
            .FirstOrDefaultAsync(item => item.Id == model.SubscriptionId
                && item.MemberId == member.Id
                && item.Status == SubscriptionStatus.Active
                && item.RemainingSessions > 0
                && item.EndDate >= today);
        if (subscription == null)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.SubscriptionId), "Gói tập không còn đủ điều kiện chuyển nhượng.");
            await PopulateTransferOptionsAsync(member.Id);
            return View(model);
        }

        var hasPendingPause = await _db.PauseRequests.AnyAsync(request =>
            request.MemberSubscriptionId == subscription.Id && request.Status == PauseStatus.Pending);
        var hasPendingTransfer = await _db.SubscriptionTransferRequests.AnyAsync(request =>
            request.SubscriptionId == subscription.Id && request.Status == SubscriptionTransferStatus.Pending);
        if (hasPendingPause || hasPendingTransfer)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty,
                "Gói đang có yêu cầu bảo lưu hoặc chuyển nhượng chờ xử lý, không thể gửi yêu cầu khác.");
            await PopulateTransferOptionsAsync(member.Id);
            return View(model);
        }

        var phone = NormalizePhone(model.RecipientPhone);
        var phoneVariants = PhoneVariants(phone);
        var candidates = await _db.Members
            .Where(candidate => candidate.UserId != null
                && candidate.Id != member.Id
                && candidate.Phone != null
                && phoneVariants.Contains(candidate.Phone))
            .ToListAsync();
        var recipients = new List<Member>();
        foreach (var candidate in candidates)
        {
            if (NormalizePhone(candidate.Phone) == phone && !string.IsNullOrWhiteSpace(candidate.UserId))
            {
                var account = await _userManager.FindByIdAsync(candidate.UserId);
                if (account != null && await _userManager.IsInRoleAsync(account, "Member"))
                    recipients.Add(candidate);
            }
        }

        if (recipients.Count != 1
            || !string.Equals(recipients[0].FullName.Trim(), model.RecipientName.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.RecipientPhone),
                "Không tìm thấy duy nhất một tài khoản võ sinh khớp với họ tên và số điện thoại này.");
            await PopulateTransferOptionsAsync(member.Id);
            return View(model);
        }

        var recipient = recipients[0];
        var request = new SubscriptionTransferRequest
        {
            SubscriptionId = subscription.Id,
            FromMemberId = member.Id,
            ToMemberId = recipient.Id,
            FromMemberName = member.FullName,
            ToMemberName = recipient.FullName,
            ToMemberPhone = recipient.Phone ?? phone,
            Reason = model.Reason.Trim(),
            Status = SubscriptionTransferStatus.Pending,
            CreatedAt = TimeHelper.NowVN()
        };
        _db.SubscriptionTransferRequests.Add(request);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        await _auditService.LogAsync("RequestTransfer", "MemberSubscription", subscription.Id.ToString(),
            $"Hội viên gửi yêu cầu chuyển gói cho {recipient.FullName}; đang chờ Admin duyệt.");
        TempData["Success"] = "Đã gửi yêu cầu chuyển nhượng. Gói chỉ đổi chủ sau khi Admin duyệt.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateTransferOptionsAsync(int memberId)
    {
        var today = TimeHelper.NowVN().Date;
        var pendingTransferIds = await _db.SubscriptionTransferRequests
            .Where(request => request.FromMemberId == memberId
                && request.Status == SubscriptionTransferStatus.Pending)
            .Select(request => request.SubscriptionId)
            .ToListAsync();
        var pendingPauseIds = await _db.PauseRequests
            .Where(request => request.MemberId == memberId && request.Status == PauseStatus.Pending)
            .Select(request => request.MemberSubscriptionId)
            .ToListAsync();
        ViewBag.TransferSubscriptions = await _db.MemberSubscriptions
            .Include(item => item.Package)
            .Where(item => item.MemberId == memberId
                && item.Status == SubscriptionStatus.Active
                && item.RemainingSessions > 0
                && item.EndDate >= today
                && !pendingTransferIds.Contains(item.Id)
                && !pendingPauseIds.Contains(item.Id))
            .OrderByDescending(item => item.EndDate)
            .ToListAsync();
    }

    private static string NormalizePhone(string? value)
    {
        var digits = new string((value ?? "").Where(char.IsDigit).ToArray());
        if (digits.StartsWith("84", StringComparison.Ordinal) && digits.Length == 11)
            return "0" + digits[2..];
        return digits;
    }

    private static string[] PhoneVariants(string normalizedPhone)
    {
        if (normalizedPhone.Length == 10 && normalizedPhone.StartsWith('0'))
            return new[] { normalizedPhone, "+84" + normalizedPhone[1..], "84" + normalizedPhone[1..] };
        return new[] { normalizedPhone };
    }

    [HttpGet("packages")]
    public async Task<IActionResult> Packages()
    {
        var member = await GetCurrentMemberAsync();
        if (member == null) return NotFound();

        ViewBag.Packages = await _db.TrainingPackages.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Id)
            .ToListAsync(HttpContext.RequestAborted);

        ViewBag.ActiveSubscription = await _db.MemberSubscriptions.AsNoTracking()
            .Include(s => s.Package)
            .Where(s => s.MemberId == member.Id && s.Status == SubscriptionStatus.Active)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);

        return View();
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
