using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

/// <summary>
/// Khu vực HLV (role Coach): Dashboard, lớp phụ trách, võ sinh, điểm danh,
/// tiến độ và lịch cá nhân. Mọi dữ liệu đều lọc theo quan hệ phân công lớp
/// thật (ClassSchedules.CoachUserId) phía server. Điểm danh đi qua
/// AttendanceService dùng chung với QR.
/// Admin đi qua /admin/coach-schedules như trước, không dùng trang này.
/// </summary>
[Authorize]
[RequireRolePermission("coach-schedule")]
[Route("coach")]
public class CoachController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IAuditService _audit;
    private readonly AttendanceService _attendance;

    public CoachController(AppDbContext db, UserManager<IdentityUser> userManager, IAuditService audit, AttendanceService? attendance = null)
    {
        _db = db;
        _userManager = userManager;
        _audit = audit;
        _attendance = attendance ?? new AttendanceService(db);
    }

    // ---------- Helpers ----------

    private async Task<IActionResult?> CoachGateAsync()
    {
        if (User.IsInRole("Admin"))
            return RedirectToAction("Index", "AdminCoachSchedules");
        if (!User.IsInRole("Coach")) return Forbid();
        return null;
    }

    private async Task<(IdentityUser User, Member? Coach, string CoachName)> CurrentCoachAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        var coach = user == null ? null : await _db.Members.AsNoTracking()
            .FirstOrDefaultAsync(m => m.UserId == user.Id, HttpContext.RequestAborted);
        var name = !string.IsNullOrWhiteSpace(coach?.FullName) ? coach.FullName
            : user?.Email ?? user?.UserName ?? user?.Id ?? "";
        return (user!, coach, name);
    }

    // AUD-05: CoachUserId là căn cứ sở hữu lớp DUY NHẤT cho quyền truy cập.
    // CoachName chỉ còn để hiển thị; lớp legacy chưa gán CoachUserId sẽ không
    // hiện với HLV nào cho tới khi Admin gán lại theo tài khoản (không đoán theo tên).
    private async Task<List<ClassSchedule>> MyClassesAsync(string userId, string coachName, CancellationToken ct)
    {
        var raw = await _db.ClassSchedules.AsNoTracking()
            .Include(s => s.ClubLocation)
            .Include(s => s.MonthOverrides)
            .Where(s => s.CoachUserId == userId)
            .ToListAsync(ct);
        // Sắp xếp trong bộ nhớ: TimeSpan không ORDER BY được ở tầng DB (SQLite trong test).
        // Ưu tiên buổi học kế tiếp (theo ngày thật); lớp cũ chưa có mẫu ngày xếp theo thứ như trước.
        return raw
            .OrderBy(s =>
            {
                var next = string.IsNullOrWhiteSpace(s.MonthDayPattern)
                    ? (DateTime?)null
                    : ClassScheduleDates.NextSessionDate(s, DateTime.Today, s.MonthOverrides);
                return next ?? DateTime.MaxValue.AddDays(((int)s.DayOfWeek + 6) % 7);
            })
            .ThenBy(s => s.StartTime).ToList();
    }

    /// <summary>Lớp có buổi học vào đúng ngày này không (mẫu ngày + ngoại lệ tháng; lớp cũ theo thứ).</summary>
    private static bool HasSessionOn(ClassSchedule cls, DateTime date)
        => !string.IsNullOrWhiteSpace(cls.MonthDayPattern)
            ? ClassScheduleDates.HasSessionOn(cls, date, cls.MonthOverrides)
            : cls.DayOfWeek == date.DayOfWeek;

    /// <summary>Thông báo dành cho HLV: chỉ của mình và không trỏ vào khu quản trị (/admin/...).</summary>
    private static System.Linq.Expressions.Expression<Func<Notification, bool>> CoachVisibleNotification(string userId)
        => n => (n.UserId == userId || n.UserId == null)
            && (n.Url == null || !n.Url.StartsWith("/admin/"));

    private async Task<bool> OwnsClassAsync(string userId, string coachName, int classId, CancellationToken ct)
        => await _db.ClassSchedules.AsNoTracking()
            .AnyAsync(s => s.Id == classId && s.CoachUserId == userId, ct);

    private static string DayLabel(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "Thứ 2", DayOfWeek.Tuesday => "Thứ 3", DayOfWeek.Wednesday => "Thứ 4",
        DayOfWeek.Thursday => "Thứ 5", DayOfWeek.Friday => "Thứ 6", DayOfWeek.Saturday => "Thứ 7",
        _ => "Chủ nhật"
    };

    // ---------- Dashboard ----------

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, coach, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var now = TimeHelper.NowVN();
        var today = now.Date;
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

        var classes = await MyClassesAsync(user.Id, coachName, HttpContext.RequestAborted);
        var ids = classes.Select(c => c.Id).ToList();

        var enrollments = ids.Count == 0 ? new List<ClassEnrollment>() : await _db.ClassEnrollments.AsNoTracking()
            .Where(e => ids.Contains(e.ClassId) && e.Status == "Active")
            .ToListAsync(HttpContext.RequestAborted);
        var distinctStudents = enrollments.Select(e => e.MemberId).Distinct().Count();

        var attendanceMonth = ids.Count == 0 ? 0 : await _db.AttendanceRecords.AsNoTracking()
            .CountAsync(a => a.ClassId != null && ids.Contains(a.ClassId.Value) && a.CheckInTime >= monthStart, HttpContext.RequestAborted);
        var noShowWeek = ids.Count == 0 ? 0 : await _db.ClassBookings.AsNoTracking()
            .CountAsync(b => ids.Contains(b.ScheduleId) && b.Status == BookingStatus.NoShow && b.BookingDate >= weekStart && b.BookingDate < weekStart.AddDays(7), HttpContext.RequestAborted);
        var attendedWeek = ids.Count == 0 ? 0 : await _db.ClassBookings.AsNoTracking()
            .CountAsync(b => ids.Contains(b.ScheduleId) && b.Status == BookingStatus.Attended && b.BookingDate >= weekStart && b.BookingDate < weekStart.AddDays(7), HttpContext.RequestAborted);

        // Võ sinh mới vào lớp trong 30 ngày gần nhất (theo EnrolledAt).
        var newStudents = ids.Count == 0 ? new List<ClassEnrollment>() : await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .Where(e => ids.Contains(e.ClassId) && e.Status == "Active" && e.EnrolledAt >= today.AddDays(-30))
            .OrderByDescending(e => e.EnrolledAt).Take(10)
            .ToListAsync(HttpContext.RequestAborted);

        var unread = await _db.Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == user.Id && !n.IsRead
                && (n.Url == null || !n.Url.StartsWith("/admin/")), HttpContext.RequestAborted);
        var recentNotifs = await _db.Notifications.AsNoTracking()
            .Where(CoachVisibleNotification(user.Id))
            .OrderByDescending(n => n.CreatedAt).Take(5)
            .ToListAsync(HttpContext.RequestAborted);

        ViewBag.Coach = coach;
        ViewBag.CoachDisplayName = coachName;
        ViewBag.ClassCount = classes.Count(c => c.IsActive);
        ViewBag.StudentCount = distinctStudents;
        ViewBag.AttendanceMonth = attendanceMonth;
        ViewBag.NoShowWeek = noShowWeek;
        ViewBag.AttendedWeek = attendedWeek;
        var denom = attendedWeek + noShowWeek;
        ViewBag.AttendanceRate = denom == 0 ? (int?)null : (int)Math.Round(attendedWeek * 100m / denom);
        ViewBag.TodayClasses = classes.Where(c => c.IsActive && HasSessionOn(c, today)).ToList();
        ViewBag.UpcomingClasses = classes.Where(c => c.IsActive && !HasSessionOn(c, today))
            .OrderBy(c => ClassScheduleDates.NextSessionDate(c, today, c.MonthOverrides) ?? DateTime.MaxValue)
            .Take(5).ToList();
        ViewBag.NextSessionByClass = classes.ToDictionary(
            c => c.Id,
            c => ClassScheduleDates.NextSessionDate(c, today, c.MonthOverrides));
        ViewBag.NewStudents = newStudents;
        ViewBag.UnreadCount = unread;
        ViewBag.RecentNotifications = recentNotifs;
        ViewBag.DayLabel = DayLabel(today.DayOfWeek);
        ViewBag.EnrolledCounts = enrollments.GroupBy(e => e.ClassId).ToDictionary(g => g.Key, g => g.Count());

        // Biểu đồ chuyên cần 7 ngày gần nhất (điểm danh QR của các lớp).
        ViewBag.Attendance7Days = ids.Count == 0 ? new List<(string Label, int Count)>() : await BuildDailyCountsAsync(ids, today.AddDays(-6), today, HttpContext.RequestAborted);

        return View(classes);
    }

    private async Task<List<(string Label, int Count)>> BuildDailyCountsAsync(List<int> ids, DateTime from, DateTime to, CancellationToken ct)
    {
        var rows = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.ClassId != null && ids.Contains(a.ClassId.Value) && a.CheckInTime >= from && a.CheckInTime < to.AddDays(1))
            .Select(a => a.CheckInTime)
            .ToListAsync(ct);
        var result = new List<(string, int)>();
        for (var d = from; d <= to; d = d.AddDays(1))
            result.Add((d.ToString("dd/MM"), rows.Count(r => r.Date == d)));
        return result;
    }

    // ---------- Lớp của tôi / chi tiết lớp ----------

    [HttpGet("classes")]
    public async Task<IActionResult> MyClasses()
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, coach, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var classes = (await MyClassesAsync(user.Id, coachName, HttpContext.RequestAborted))
            .Where(c => c.IsActive).ToList();
        var ids = classes.Select(c => c.Id).ToList();
        ViewBag.EnrolledCounts = ids.Count == 0 ? new Dictionary<int, int>() : await _db.ClassEnrollments.AsNoTracking()
            .Where(e => ids.Contains(e.ClassId) && e.Status == "Active")
            .GroupBy(e => e.ClassId).ToDictionaryAsync(g => g.Key, g => g.Count(), HttpContext.RequestAborted);
        ViewBag.CoachDisplayName = coachName;
        return View(classes);
    }

    [HttpGet("class-detail/{id}")]
    public async Task<IActionResult> ClassDetail(int id, DateTime? date)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();
        if (!await OwnsClassAsync(user.Id, coachName, id, HttpContext.RequestAborted)) return Forbid();

        var schedule = await _db.ClassSchedules.FindAsync(id, HttpContext.RequestAborted);
        if (schedule == null) return NotFound();

        IQueryable<ClassBooking> bookingQuery = _db.ClassBookings
            .IgnoreQueryFilters()
            .Include(b => b.Member)
            .Where(b => b.ScheduleId == id && b.Status == BookingStatus.Booked);
        if (date.HasValue)
        {
            var selectedDate = date.Value.Date;
            bookingQuery = bookingQuery.Where(b => b.BookingDate >= selectedDate && b.BookingDate < selectedDate.AddDays(1));
            ViewBag.SelectedDate = selectedDate.ToString("yyyy-MM-dd");
            ViewBag.BookingPeriod = $"ngày {selectedDate:dd/MM/yyyy}";
        }
        else
        {
            var today = TimeHelper.NowVN().Date;
            var startOfWeek = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            bookingQuery = bookingQuery.Where(b => b.BookingDate >= startOfWeek && b.BookingDate < startOfWeek.AddDays(7));
            ViewBag.SelectedDate = "";
            ViewBag.BookingPeriod = "tuần này";
        }

        var bookings = await bookingQuery.OrderBy(b => b.BookingDate).ToListAsync(HttpContext.RequestAborted);
        ViewBag.Schedule = schedule;

        var thisMonth = TimeHelper.NowVN();
        ViewBag.Enrollments = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .Where(e => e.ClassId == id && e.Status == "Active")
            .OrderBy(e => e.Member!.FullName)
            .ToListAsync(HttpContext.RequestAborted);
        ViewBag.AttendanceByMember = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.ClassId == id)
            .GroupBy(a => a.MemberId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), HttpContext.RequestAborted);
        ViewBag.AttendanceThisMonth = await _db.AttendanceRecords.AsNoTracking()
            .CountAsync(a => a.ClassId == id && a.CheckInTime.Year == thisMonth.Year && a.CheckInTime.Month == thisMonth.Month, HttpContext.RequestAborted);

        return View(bookings);
    }

    // ---------- Võ sinh của lớp ----------

    [HttpGet("students")]
    public async Task<IActionResult> Students(int? classId, string? search)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var classes = await MyClassesAsync(user.Id, coachName, HttpContext.RequestAborted);
        var ids = classes.Where(c => c.IsActive).Select(c => c.Id).ToList();
        if (classId.HasValue && !ids.Contains(classId.Value)) return Forbid();

        var query = _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member).Include(e => e.ClassSchedule)
            .Where(e => ids.Contains(e.ClassId) && e.Status == "Active");
        if (classId.HasValue) query = query.Where(e => e.ClassId == classId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(e => e.Member!.FullName.Contains(s));
        }
        var rows = await query.OrderBy(e => e.ClassSchedule!.Name).ThenBy(e => e.Member!.FullName).ToListAsync(HttpContext.RequestAborted);

        ViewBag.Classes = classes.Where(c => c.IsActive).ToList();
        ViewBag.SelectedClassId = classId;
        ViewBag.Search = search;
        ViewBag.CoachDisplayName = coachName;
        return View(rows);
    }

    [HttpGet("student/{id}")]
    public async Task<IActionResult> StudentDetail(int id)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var enrollment = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member).Include(e => e.ClassSchedule)
            .FirstOrDefaultAsync(e => e.MemberId == id && e.Status == "Active", HttpContext.RequestAborted);
        if (enrollment == null || !await OwnsClassAsync(user.Id, coachName, enrollment.ClassId, HttpContext.RequestAborted))
            return Forbid();

        var memberId = enrollment.MemberId;
        ViewBag.Enrollment = enrollment;
        ViewBag.Member = enrollment.Member;
        ViewBag.Subscription = await _db.MemberSubscriptions.AsNoTracking()
            .Where(s => s.MemberId == memberId && s.Status == SubscriptionStatus.Active)
            .OrderByDescending(s => s.EndDate).FirstOrDefaultAsync(HttpContext.RequestAborted);
        ViewBag.AttendanceHistory = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.MemberId == memberId).OrderByDescending(a => a.CheckInTime).Take(30)
            .ToListAsync(HttpContext.RequestAborted);
        ViewBag.ProgressNotes = await _db.ProgressNotes.AsNoTracking()
            .Where(p => p.MemberId == memberId).OrderByDescending(p => p.Date).Take(20)
            .ToListAsync(HttpContext.RequestAborted);
        return View();
    }

    // ---------- Điểm danh theo lớp (bổ sung cho QR, chống trùng theo buổi) ----------

    [HttpGet("attendance/{classId}")]
    public async Task<IActionResult> Attendance(int classId, DateTime? date)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();
        if (!await OwnsClassAsync(user.Id, coachName, classId, HttpContext.RequestAborted)) return Forbid();

        var day = (date ?? TimeHelper.NowVN()).Date;
        var roster = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .Where(e => e.ClassId == classId && e.Status == "Active")
            .OrderBy(e => e.Member!.FullName)
            .ToListAsync(HttpContext.RequestAborted);
        // Trạng thái trong ngày: đã có AttendanceRecord (QR hoặc tay) trong ngày này.
        var presentIds = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.ClassId == classId && a.CheckInTime >= day && a.CheckInTime < day.AddDays(1))
            .Select(a => a.MemberId).Distinct().ToListAsync(HttpContext.RequestAborted);
        var schedule = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(s => s.Id == classId, HttpContext.RequestAborted);

        ViewBag.ClassSchedule = schedule;
        ViewBag.Date = day;
        ViewBag.PresentIds = presentIds.ToHashSet();
        return View(roster);
    }

    [HttpPost("attendance/{classId}/mark")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAttendance(int classId, int memberId, DateTime date, string? note)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();
        if (!await OwnsClassAsync(user.Id, coachName, classId, HttpContext.RequestAborted)) return Forbid();

        var enrolled = await _db.ClassEnrollments.AnyAsync(
            e => e.ClassId == classId && e.MemberId == memberId && e.Status == "Active", HttpContext.RequestAborted);
        if (!enrolled) return Forbid();

        var day = date.Date;
        // Đợt 11/đợt 4: qua AttendanceService — gắn đúng subscription, kiểm tra gói
        // còn hiệu lực/còn buổi, KHÔNG trừ buổi (quyết định đã chốt).
        var fullNote = string.IsNullOrWhiteSpace(note) ? $"HLV điểm danh tay ({user.Email})" : $"HLV điểm danh tay ({user.Email}): {note.Trim()}";
        var (record, error) = await _attendance.RecordCoachAttendanceAsync(classId, memberId, day, fullNote, HttpContext.RequestAborted);
        if (error != null || record == null)
        {
            TempData["Error"] = error ?? "Không thể điểm danh.";
            return RedirectToAction(nameof(Attendance), new { classId, date = day.ToString("yyyy-MM-dd") });
        }
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        _audit.AddLog("coach-attendance-mark", "AttendanceRecord", memberId.ToString(),
            $"ClassId={classId}; Date={day:yyyy-MM-dd}; CheckInTime={record.CheckInTime:yyyy-MM-dd HH:mm:ss}; SubscriptionId={record.MemberSubscriptionId}");
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Success"] = "Đã ghi nhận có mặt.";
        return RedirectToAction(nameof(Attendance), new { classId, date = day.ToString("yyyy-MM-dd") });
    }

    [HttpPost("attendance/{classId}/unmark")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnmarkAttendance(int classId, int memberId, DateTime date)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();
        if (!await OwnsClassAsync(user.Id, coachName, classId, HttpContext.RequestAborted)) return Forbid();

        var day = date.Date;
        // Chỉ hủy bản ghi điểm danh tay (chưa từng trừ buổi). Bản ghi QR đã trừ buổi
        // bị AttendanceService từ chối để tránh mất buổi không hoàn.
        var (removed, error) = await _attendance.RemoveCoachAttendanceAsync(classId, memberId, day, HttpContext.RequestAborted);
        if (!removed)
        {
            TempData["Error"] = error ?? "Không tìm thấy bản ghi điểm danh để hủy.";
            return RedirectToAction(nameof(Attendance), new { classId, date = day.ToString("yyyy-MM-dd") });
        }
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        _audit.AddLog("coach-attendance-unmark", "AttendanceRecord", memberId.ToString(),
            $"ClassId={classId}; Date={day:yyyy-MM-dd} (manual, no session deducted)");
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Success"] = "Đã hủy ghi nhận có mặt (đã lưu dấu vết thao tác trong nhật ký hệ thống).";
        return RedirectToAction(nameof(Attendance), new { classId, date = day.ToString("yyyy-MM-dd") });
    }

    // ---------- Tiến độ võ sinh ----------

    [HttpGet("progress/{memberId}")]
    public async Task<IActionResult> Progress(int memberId)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var enrollment = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .FirstOrDefaultAsync(e => e.MemberId == memberId && e.Status == "Active", HttpContext.RequestAborted);
        if (enrollment == null || !await OwnsClassAsync(user.Id, coachName, enrollment.ClassId, HttpContext.RequestAborted))
            return Forbid();

        ViewBag.Member = enrollment.Member;
        ViewBag.Notes = await _db.ProgressNotes.AsNoTracking()
            .Where(p => p.MemberId == memberId).OrderByDescending(p => p.Date).ToListAsync(HttpContext.RequestAborted);
        return View(new ProgressNoteInputModel { MemberId = memberId });
    }

    [HttpPost("progress/{memberId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddProgress(int memberId, [Bind(Prefix = "")] ProgressNoteInputModel model)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var enrollment = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .FirstOrDefaultAsync(e => e.MemberId == memberId && e.Status == "Active", HttpContext.RequestAborted);
        if (enrollment == null || !await OwnsClassAsync(user.Id, coachName, enrollment.ClassId, HttpContext.RequestAborted))
            return Forbid();
        if (!ModelState.IsValid)
        {
            ViewBag.Member = enrollment.Member;
            ViewBag.Notes = await _db.ProgressNotes.AsNoTracking()
                .Where(p => p.MemberId == memberId).OrderByDescending(p => p.Date).ToListAsync(HttpContext.RequestAborted);
            return View("Progress", model);
        }

        var member = await _db.Members.FindAsync([memberId], HttpContext.RequestAborted);
        _db.ProgressNotes.Add(new ProgressNote
        {
            MemberId = memberId,
            CoachId = user.Id,
            CoachName = coachName,
            ClassId = enrollment.ClassId,
            Note = model.Note.Trim(),
            Date = TimeHelper.NowVN()
        });
        if (member != null && !string.IsNullOrEmpty(model.NewLevel) && model.NewLevel != member.Level)
            member.Level = model.NewLevel.Trim();
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Success"] = "Đã ghi nhận tiến độ.";
        return RedirectToAction(nameof(StudentDetail), new { id = memberId });
    }

    // ---------- Lịch cá nhân ----------

    [HttpGet("schedule")]
    public async Task<IActionResult> Schedule(int? year = null, int? month = null)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var today = TimeHelper.NowVN().Date;
        var y = year is >= 2000 and <= 2100 ? year.Value : today.Year;
        var m = month is >= 1 and <= 12 ? month.Value : today.Month;
        var monthStart = new DateTime(y, m, 1);

        var classes = (await MyClassesAsync(user.Id, coachName, HttpContext.RequestAborted)).Where(c => c.IsActive).ToList();

        // Buổi học theo ngày trong tháng đang xem (mẫu ngày + ngoại lệ; lớp cũ theo thứ).
        var sessionsByDay = new Dictionary<int, List<ClassSchedule>>();
        foreach (var cls in classes)
        {
            IEnumerable<DateTime> dates;
            if (!string.IsNullOrWhiteSpace(cls.MonthDayPattern))
            {
                dates = ClassScheduleDates.SessionDatesInMonth(cls, y, m, cls.MonthOverrides);
            }
            else
            {
                dates = Enumerable.Range(1, DateTime.DaysInMonth(y, m))
                    .Select(d => new DateTime(y, m, d))
                    .Where(d => d.DayOfWeek == cls.DayOfWeek);
            }
            foreach (var date in dates)
            {
                if (!sessionsByDay.TryGetValue(date.Day, out var list))
                {
                    list = new List<ClassSchedule>();
                    sessionsByDay[date.Day] = list;
                }
                list.Add(cls);
            }
        }
        foreach (var list in sessionsByDay.Values)
        {
            list.Sort((a, b) => a.StartTime != b.StartTime ? a.StartTime.CompareTo(b.StartTime) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

        ViewBag.CoachDisplayName = coachName;
        ViewBag.Today = today;
        ViewBag.SelectedYear = y;
        ViewBag.SelectedMonth = m;
        ViewBag.MonthStart = monthStart;
        ViewBag.SessionsByDay = sessionsByDay;
        return View(classes);
    }

    // ---------- Thông báo ----------

    [HttpGet("notifications")]
    public async Task<IActionResult> Notifications()
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, _) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var items = await _db.Notifications.AsNoTracking()
            .Where(CoachVisibleNotification(user.Id))
            .OrderByDescending(n => n.CreatedAt).Take(50)
            .ToListAsync(HttpContext.RequestAborted);
        ViewBag.UnreadCount = items.Count(n => n.UserId == user.Id && !n.IsRead);
        return View(items);
    }

    [HttpPost("notifications/mark-read/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNotificationRead(int id)
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, _) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var item = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == user.Id, HttpContext.RequestAborted);
        if (item != null && !item.IsRead)
        {
            item.IsRead = true;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
        }
        return RedirectToAction(nameof(Notifications));
    }

    [HttpPost("notifications/mark-all-read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, _, _) = await CurrentCoachAsync();
        if (user == null) return Challenge();

        var items = await _db.Notifications.Where(n => n.UserId == user.Id && !n.IsRead).ToListAsync(HttpContext.RequestAborted);
        foreach (var i in items) i.IsRead = true;
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        return RedirectToAction(nameof(Notifications));
    }

    // ---------- Hồ sơ cá nhân ----------

    [HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        var gate = await CoachGateAsync();
        if (gate != null) return gate;
        var (user, coach, coachName) = await CurrentCoachAsync();
        if (user == null) return Challenge();
        ViewBag.Coach = coach;
        ViewBag.CoachDisplayName = coachName;
        ViewBag.User = user;
        return View();
    }
}
