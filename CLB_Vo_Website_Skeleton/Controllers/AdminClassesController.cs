using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels.AdminClasses;
using Microsoft.AspNetCore.Authorization;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

/// <summary>
/// Quản lý lớp võ sinh + xếp lớp (ClassEnrollments).
/// Quyền: class-management (Admin luôn qua, Staff/Coach mặc định có).
/// Lớp học vẫn là ClassSchedule — không tạo bảng lớp trùng lặp.
/// </summary>
[Authorize]
[RequireRolePermission("class-management")]
[Route("admin/classes")]
public class AdminClassesController : Controller
{
    private const string CoachRole = "Coach";
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;

    public AdminClassesController(AppDbContext db, UserManager<IdentityUser> userManager, IAuditService audit, INotificationService notifications)
    {
        _db = db;
        _userManager = userManager;
        _audit = audit;
        _notifications = notifications;
    }

    private string Actor => User.Identity?.Name ?? "system";

    private static string DayLabelVi(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "Thứ 2", DayOfWeek.Tuesday => "Thứ 3", DayOfWeek.Wednesday => "Thứ 4",
        DayOfWeek.Thursday => "Thứ 5", DayOfWeek.Friday => "Thứ 6", DayOfWeek.Saturday => "Thứ 7",
        _ => "Chủ nhật"
    };

    /// <summary>Gửi thông báo cho HLV phụ trách lớp nếu lớp đã gán CoachUserId hợp lệ.</summary>
    private async Task NotifyCoachAsync(ClassSchedule cls, string title, string body, string url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cls.CoachUserId))
            return;
        try
        {
            await _notifications.NotifyUserAsync(cls.CoachUserId, title, body, url, ct);
        }
        catch
        {
            // Thông báo lỗi không được làm hỏng nghiệp vụ chính.
        }
    }

    // ---------------- Tổng quan (Dashboard) ----------------
    [HttpGet("")]
    public async Task<IActionResult> Index(
        string? search = null, string? status = null, string? discipline = null,
        string? sort = "name", int page = 1, int pageSize = 12, CancellationToken ct = default)
    {
        var query = _db.ClassSchedules.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(c => c.Name.Contains(s) || (c.ClassCode != null && c.ClassCode.Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(discipline))
            query = query.Where(c => c.Discipline == discipline);

        query = sort switch
        {
            "capacity" => query.OrderByDescending(c => c.Enrollments.Count(e => e.Status == "Active")),
            "newest" => query.OrderByDescending(c => c.Id),
            _ => query.OrderBy(c => c.Name)
        };

        var paged = await PagedList<ClassListItemViewModel>.CreateAsync(
            query.Select(c => new ClassListItemViewModel
            {
                Id = c.Id,
                Name = c.Name,
                ClassCode = c.ClassCode,
                Discipline = c.Discipline,
                CoachName = c.CoachName,
                CoachUserId = c.CoachUserId,
                DayOfWeek = c.DayOfWeek,
                MonthDayPattern = c.MonthDayPattern,
                StartTime = c.StartTime,
                EndTime = c.EndTime,
                LocationName = c.ClubLocation != null ? c.ClubLocation.Name : null,
                Capacity = c.Capacity,
                EnrolledCount = c.Enrollments.Count(e => e.Status == "Active"),
                Status = c.Status,
                IsActive = c.IsActive
            }), page, Math.Clamp(pageSize, 6, 48), ct);

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.Discipline = discipline;
        ViewBag.Sort = sort;
        ViewBag.DisciplineOptions = ClassDiscipline.Options(discipline);
        ViewBag.StatusOptions = new List<SelectListItem>
        {
            new() { Value = "", Text = "Tất cả trạng thái" },
            new() { Value = ClassStatus.Active, Text = "Đang hoạt động", Selected = status == ClassStatus.Active },
            new() { Value = ClassStatus.Suspended, Text = "Tạm ngưng", Selected = status == ClassStatus.Suspended },
            new() { Value = ClassStatus.Ended, Text = "Đã kết thúc", Selected = status == ClassStatus.Ended }
        };
        return View(paged);
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct = default)
    {
        var classes = await _db.ClassSchedules.AsNoTracking()
            .Select(c => new ClassListItemViewModel
            {
                Id = c.Id, Name = c.Name, ClassCode = c.ClassCode, Discipline = c.Discipline,
                CoachName = c.CoachName, DayOfWeek = c.DayOfWeek, MonthDayPattern = c.MonthDayPattern,
                StartTime = c.StartTime, EndTime = c.EndTime,
                LocationName = c.ClubLocation != null ? c.ClubLocation.Name : null,
                Capacity = c.Capacity,
                EnrolledCount = c.Enrollments.Count(e => e.Status == "Active"),
                Status = c.Status, IsActive = c.IsActive
            }).ToListAsync(ct);

        var enrolledMemberIds = await _db.ClassEnrollments.AsNoTracking()
            .Where(e => e.Status == "Active").Select(e => e.MemberId).Distinct().ToListAsync(ct);
        var eligibleCount = await _db.Members.AsNoTracking()
            .CountAsync(m => !m.IsDeleted && m.Role != "HLV" && m.Role != "Coach", ct);

        var vm = new ClassDashboardViewModel
        {
            TotalClasses = classes.Count,
            ActiveClasses = classes.Count(c => c.Status == ClassStatus.Active),
            SuspendedClasses = classes.Count(c => c.Status == ClassStatus.Suspended),
            EndedClasses = classes.Count(c => c.Status == ClassStatus.Ended),
            EnrolledMembers = enrolledMemberIds.Count,
            UnenrolledMembers = Math.Max(0, eligibleCount - enrolledMemberIds.Count),
            ClassesWithSeats = classes.Count(c => c.Status == ClassStatus.Active && !c.IsFull),
            FullClasses = classes.Count(c => c.IsFull),
            RecentClasses = classes.OrderByDescending(c => c.Id).Take(5).ToList(),
            UpcomingClasses = classes.Where(c => c.Status == ClassStatus.Active)
                .OrderBy(c => c.DayOfWeek).ThenBy(c => c.StartTime).Take(6).ToList(),
            MembersPerClass = classes.OrderByDescending(c => c.EnrolledCount)
                .Take(8).Select(c => (c.Name, c.EnrolledCount)).ToList(),
            ClassesPerDiscipline = classes.GroupBy(c => string.IsNullOrWhiteSpace(c.Discipline) ? "Chưa phân bộ môn" : c.Discipline!)
                .Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).ToList()
        };
        return View(vm);
    }

    // ---------------- Tạo / Sửa lớp ----------------
    [HttpGet("create")]
    public async Task<IActionResult> Create(CancellationToken ct = default)
    {
        var model = new ClassInputViewModel();
        await FillFormOptionsAsync(model, ct);
        return View(model);
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClassInputViewModel model, CancellationToken ct = default)
    {
        await ValidateClassInputAsync(model, null, ct);
        if (!ModelState.IsValid)
        {
            await FillFormOptionsAsync(model, ct);
            return View(model);
        }

        var entity = new ClassSchedule
        {
            Name = model.Name.Trim(),
            ClassCode = string.IsNullOrWhiteSpace(model.ClassCode) ? null : model.ClassCode.Trim().ToUpperInvariant(),
            Discipline = string.IsNullOrWhiteSpace(model.Discipline) ? null : model.Discipline.Trim(),
            MonthDayPattern = ClassScheduleDates.FormatPattern(model.SelectedDays),
            StartDate = new DateTime(model.PickerYear, model.PickerMonth, 1),
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            CoachUserId = model.CoachUserId,
            CoachName = await ResolveCoachNameAsync(model.CoachUserId, model.CoachName, ct) ?? "",
            ClubLocationId = model.ClubLocationId,
            Capacity = model.Capacity,
            Status = NormalizeStatus(model.Status),
            IsActive = model.IsActive && NormalizeStatus(model.Status) == ClassStatus.Active
        };
        ClassScheduleDates.SyncDisplayWeekday(entity);
        _db.ClassSchedules.Add(entity);
        await _db.SaveChangesAsync(ct);
        // "Đặt cho các tháng khác giống nhau" (mặc định tích): ghi ngoại lệ tháng cho
        // 3 tháng quanh tháng đang xem để sửa tháng này không đổi các tháng khác.
        if (model.ApplyToOtherMonths)
        {
            ClassMonthOverrideApplier.Apply(_db, entity.Id, model.PickerYear, model.PickerMonth,
                model.SelectedDays, applyToOtherMonths: true);
            await _db.SaveChangesAsync(ct);
        }
        await _audit.LogAsync("class-create", "ClassSchedule", entity.Id.ToString(), entity.Name);
        await NotifyCoachAsync(entity, "Bạn được phân công lớp mới",
            $"Bạn được phân công phụ trách lớp “{entity.Name}” — {ClassScheduleDates.Describe(entity)}.",
            $"/coach/class-detail/{entity.Id}", ct);
        TempData["ClassSuccess"] = $"Đã tạo lớp “{entity.Name}”.";
        return RedirectToAction(nameof(Details), new { id = entity.Id });
    }

    [HttpGet("edit/{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var c = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return NotFound();
        var today = DateTime.Today;
        var overrides = await _db.ClassScheduleMonthOverrides.AsNoTracking()
            .Where(o => o.ClassScheduleId == c.Id)
            .OrderBy(o => o.MonthStart)
            .ToListAsync(ct);
        var monthOverride = overrides.FirstOrDefault(o => o.MonthStart == new DateTime(today.Year, today.Month, 1));
        var model = new ClassInputViewModel
        {
            Id = c.Id, Name = c.Name, ClassCode = c.ClassCode, Discipline = c.Discipline,
            DayOfWeek = c.DayOfWeek, StartTime = c.StartTime, EndTime = c.EndTime,
            CoachName = c.CoachName, CoachUserId = c.CoachUserId, ClubLocationId = c.ClubLocationId,
            Capacity = c.Capacity, Status = c.Status, IsActive = c.IsActive,
            SelectedDays = ClassScheduleDates.ParsePattern(
                monthOverride?.DayPattern ?? c.MonthDayPattern),
            PickerYear = today.Year,
            PickerMonth = today.Month,
            ApplyToOtherMonths = true
        };
        ViewBag.MonthOverrides = overrides;
        ViewBag.CurrentMonthDays = ClassScheduleDates.SessionDatesInMonth(c, today.Year, today.Month, overrides);
        await FillFormOptionsAsync(model, ct);
        return View(model);
    }

    [HttpPost("edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ClassInputViewModel model, CancellationToken ct = default)
    {
        var entity = await _db.ClassSchedules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound();
        await ValidateClassInputAsync(model, id, ct);
        if (!ModelState.IsValid)
        {
            await FillFormOptionsAsync(model, ct);
            return View(model);
        }

        var status = NormalizeStatus(model.Status);
        var previousCoachUserId = entity.CoachUserId;
        var previousPattern = entity.MonthDayPattern;
        var previousStart = entity.StartTime;
        var previousEnd = entity.EndTime;
        entity.Name = model.Name.Trim();
        entity.ClassCode = string.IsNullOrWhiteSpace(model.ClassCode) ? null : model.ClassCode.Trim().ToUpperInvariant();
        entity.Discipline = string.IsNullOrWhiteSpace(model.Discipline) ? null : model.Discipline.Trim();
        entity.MonthDayPattern = ClassScheduleDates.FormatPattern(model.SelectedDays);
        if (!entity.StartDate.HasValue)
            entity.StartDate = new DateTime(model.PickerYear, model.PickerMonth, 1);
        ClassScheduleDates.SyncDisplayWeekday(entity);
        entity.StartTime = model.StartTime;
        entity.EndTime = model.EndTime;
        entity.CoachUserId = model.CoachUserId;
        entity.CoachName = await ResolveCoachNameAsync(model.CoachUserId, model.CoachName, ct) ?? "";
        entity.ClubLocationId = model.ClubLocationId;
        entity.Capacity = model.Capacity;
        entity.Status = status;
        entity.IsActive = model.IsActive && status == ClassStatus.Active;
        await _db.SaveChangesAsync(ct);
        // Ngoại lệ theo tháng: tích "đặt cho các tháng khác giống nhau" -> ghi cho 3 tháng
        // quanh tháng đang xem; bỏ tích -> CHỈ tháng đang xem đổi, tháng khác giữ nguyên.
        ClassMonthOverrideApplier.Apply(_db, entity.Id, model.PickerYear, model.PickerMonth,
            model.SelectedDays, model.ApplyToOtherMonths);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("class-update", "ClassSchedule", entity.Id.ToString(), entity.Name);
        if (!string.IsNullOrWhiteSpace(previousCoachUserId)
            && previousCoachUserId != entity.CoachUserId)
        {
            var previousClass = new ClassSchedule { Id = entity.Id, Name = entity.Name, CoachUserId = previousCoachUserId };
            await NotifyCoachAsync(previousClass, "Đã thay đổi phân công lớp",
                $"Bạn không còn phụ trách lớp “{entity.Name}”. Liên hệ quản trị nếu cần hỗ trợ.",
                "/coach/classes", ct);
        }
        if (!string.IsNullOrWhiteSpace(entity.CoachUserId)
            && (previousCoachUserId != entity.CoachUserId
                || previousPattern != entity.MonthDayPattern
                || previousStart != entity.StartTime
                || previousEnd != entity.EndTime))
        {
            await NotifyCoachAsync(entity, "Phân công/lịch lớp có thay đổi",
                string.IsNullOrWhiteSpace(previousCoachUserId)
                    ? $"Bạn được phân công phụ trách lớp “{entity.Name}” — {ClassScheduleDates.Describe(entity)}."
                    : $"Lịch lớp “{entity.Name}” đã thay đổi thành {ClassScheduleDates.Describe(entity)}.",
                $"/coach/class-detail/{entity.Id}", ct);
        }
        TempData["ClassSuccess"] = $"Đã cập nhật lớp “{entity.Name}”.";
        return RedirectToAction(nameof(Details), new { id = entity.Id });
    }

    /// <summary>
    /// Sửa ngày của RIÊNG một tháng (nghỉ lễ / thêm buổi đột xuất): tích
    /// "Đặt cho các tháng khác giống nhau" mới lan sang các tháng lân cận
    /// (tối đa 3 tháng quanh tháng đang sửa); bỏ tích thì chỉ tháng này đổi.
    /// ClearOverride=true: xoá ngoại lệ, tháng này trở về mẫu hằng tháng.
    /// </summary>
    [HttpGet("edit/{id:int}/month")]
    public async Task<IActionResult> EditMonth(int id, int? year = null, int? month = null, CancellationToken ct = default)
    {
        var cls = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (cls == null) return NotFound();
        var today = DateTime.Today;
        var y = year is >= 2000 and <= 2100 ? year.Value : today.Year;
        var m = month is >= 1 and <= 12 ? month.Value : today.Month;
        var monthStart = new DateTime(y, m, 1);
        var monthOverride = await _db.ClassScheduleMonthOverrides.AsNoTracking()
            .FirstOrDefaultAsync(o => o.ClassScheduleId == id && o.MonthStart == monthStart, ct);
        var overrides = await _db.ClassScheduleMonthOverrides.AsNoTracking()
            .Where(o => o.ClassScheduleId == id)
            .OrderBy(o => o.MonthStart)
            .ToListAsync(ct);

        ViewBag.Class = cls;
        ViewBag.MonthOverrides = overrides;
        ViewBag.HasOverride = monthOverride != null;
        var model = new ClassMonthOverrideInputModel
        {
            OverrideYear = y,
            OverrideMonth = m,
            OverrideDays = ClassScheduleDates.ParsePattern(monthOverride?.DayPattern ?? cls.MonthDayPattern),
            ApplyToOtherMonths = true
        };
        return View(model);
    }

    [HttpPost("edit/{id:int}/month")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditMonth(int id, ClassMonthOverrideInputModel model, CancellationToken ct = default)
    {
        var cls = await _db.ClassSchedules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (cls == null) return NotFound();
        if (model.OverrideMonth is < 1 or > 12 || model.OverrideYear is < 2000 or > 2100)
        {
            TempData["ClassError"] = "Tháng không hợp lệ.";
            return RedirectToAction(nameof(EditMonth), new { id });
        }
        if (model.OverrideDays.Any(d => d is < 1 or > 31))
        {
            TempData["ClassError"] = "Ngày trong tháng phải từ 1 đến 31.";
            return RedirectToAction(nameof(EditMonth), new { id, year = model.OverrideYear, month = model.OverrideMonth });
        }

        var monthStart = new DateTime(model.OverrideYear, model.OverrideMonth, 1);
        if (model.ClearOverride)
        {
            ClassMonthOverrideApplier.Clear(_db, id, monthStart);
            await _db.SaveChangesAsync(ct);
            await _audit.LogAsync("class-month-clear", "ClassSchedule", id.ToString(),
                $"Xoá ngoại lệ tháng {model.OverrideMonth}/{model.OverrideYear} của lớp {cls.Name}");
            TempData["ClassSuccess"] = $"Tháng {model.OverrideMonth}/{model.OverrideYear} của lớp “{cls.Name}” đã trở về mẫu hằng tháng.";
        }
        else
        {
            ClassMonthOverrideApplier.Apply(_db, id, model.OverrideYear, model.OverrideMonth,
                model.OverrideDays, model.ApplyToOtherMonths);
            await _db.SaveChangesAsync(ct);
            await _audit.LogAsync("class-month-override", "ClassSchedule", id.ToString(),
                $"Đặt ngày tháng {model.OverrideMonth}/{model.OverrideYear} cho lớp {cls.Name}: {string.Join(",", model.OverrideDays.Distinct().OrderBy(d => d))}");
            TempData["ClassSuccess"] = model.OverrideDays.Count == 0
                ? $"Tháng {model.OverrideMonth}/{model.OverrideYear} của lớp “{cls.Name}” đặt nghỉ toàn bộ."
                : $"Đã đặt ngày cho tháng {model.OverrideMonth}/{model.OverrideYear} của lớp “{cls.Name}”: {string.Join(", ", model.OverrideDays.Distinct().OrderBy(d => d))}.";
            if (model.ApplyToOtherMonths)
                TempData["ClassSuccess"] += " Đã áp dụng giống nhau cho 3 tháng quanh tháng này.";
        }

        await NotifyCoachAsync(cls, "Lịch lớp có điều chỉnh theo tháng",
            TempData["ClassSuccess"]?.ToString() ?? $"Lịch lớp “{cls.Name}” tháng {model.OverrideMonth}/{model.OverrideYear} đã thay đổi.",
            "/coach/schedule", ct);
        return RedirectToAction(nameof(EditMonth), new { id, year = model.OverrideYear, month = model.OverrideMonth });
    }

    // Ngừng hoạt động (không xóa cứng khi đã có võ sinh) / mở lại
    [HttpPost("toggle-status/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id, CancellationToken ct = default)
    {
        var c = await _db.ClassSchedules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return NotFound();
        var toActive = c.Status != ClassStatus.Active;
        c.Status = toActive ? ClassStatus.Active : ClassStatus.Suspended;
        c.IsActive = toActive;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(toActive ? "class-activate" : "class-suspend", "ClassSchedule", c.Id.ToString(), c.Name);
        await NotifyCoachAsync(c,
            toActive ? "Lớp đã mở lại" : "Lớp đã tạm ngưng",
            toActive
                ? $"Lớp “{c.Name}” đã được mở lại. Lịch: {DayLabelVi(c.DayOfWeek)} {c.StartTime:hh\\:mm}–{c.EndTime:hh\\:mm}."
                : $"Lớp “{c.Name}” đã được tạm ngưng. Liên hệ quản trị để biết thêm chi tiết.",
            $"/coach/class-detail/{c.Id}", ct);
        TempData["ClassSuccess"] = toActive ? $"Đã mở lại lớp “{c.Name}”." : $"Đã tạm ngưng lớp “{c.Name}”.";
        return RedirectToAction(Request.Headers["Referer"].ToString().Contains("/details") ? nameof(Details) : nameof(Index),
            Request.Headers["Referer"].ToString().Contains("/details") ? new { id } : null);
    }

    [HttpPost("delete/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var c = await _db.ClassSchedules.Include(x => x.Enrollments).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return NotFound();
        var activeCount = c.Enrollments.Count(e => e.Status == "Active");
        if (activeCount > 0)
        {
            TempData["ClassError"] = $"Không thể xóa lớp “{c.Name}” vì còn {activeCount} võ sinh đang học. Hãy gỡ võ sinh khỏi lớp hoặc tạm ngưng lớp trước.";
            return RedirectToAction(nameof(Details), new { id });
        }
        _db.ClassSchedules.Remove(c);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("class-delete", "ClassSchedule", c.Id.ToString(), c.Name);
        TempData["ClassSuccess"] = $"Đã xóa lớp “{c.Name}”.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- Chi tiết lớp ----------------
    [HttpGet("details/{id:int}")]
    public async Task<IActionResult> Details(int id, string? search = null, string? sort = "name", int page = 1, CancellationToken ct = default)
    {
        var c = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return NotFound();

        var enrollQuery = _db.ClassEnrollments.AsNoTracking().Where(e => e.ClassId == id && e.Status == "Active");
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            enrollQuery = enrollQuery.Where(e => e.Member != null && (e.Member.FullName.Contains(s) || e.Member.Phone != null && e.Member.Phone.Contains(s)));
        }
        enrollQuery = sort switch
        {
            "newest" => enrollQuery.OrderByDescending(e => e.EnrolledAt),
            "oldest" => enrollQuery.OrderBy(e => e.EnrolledAt),
            _ => enrollQuery.OrderBy(e => e.Member!.FullName)
        };

        var members = await PagedList<ClassMemberRowViewModel>.CreateAsync(
            enrollQuery.Select(e => new ClassMemberRowViewModel
            {
                EnrollmentId = e.Id,
                MemberId = e.MemberId,
                FullName = e.Member!.FullName,
                Phone = e.Member.Phone,
                AvatarUrl = e.Member.AvatarUrl,
                EnrolledAt = e.EnrolledAt,
                Status = e.Status,
                AttendanceCount = _db.AttendanceRecords.Count(a => a.MemberId == e.MemberId && a.ClassId == id)
            }), page, 12, ct);

        var now = TimeHelper.NowVN();
        var vm = new ClassDetailViewModel
        {
            Class = new ClassListItemViewModel
            {
                Id = c.Id, Name = c.Name, ClassCode = c.ClassCode, Discipline = c.Discipline,
                CoachName = c.CoachName, CoachUserId = c.CoachUserId, DayOfWeek = c.DayOfWeek,
                MonthDayPattern = c.MonthDayPattern,
                StartTime = c.StartTime, EndTime = c.EndTime,
                LocationName = c.ClubLocationId.HasValue
                    ? await _db.ClubLocations.AsNoTracking().Where(l => l.Id == c.ClubLocationId.Value).Select(l => l.Name).FirstOrDefaultAsync(ct) : null,
                Capacity = c.Capacity,
                EnrolledCount = await _db.ClassEnrollments.AsNoTracking().CountAsync(e => e.ClassId == id && e.Status == "Active", ct),
                Status = c.Status, IsActive = c.IsActive
            },
            Members = members,
            AttendanceThisMonth = await _db.AttendanceRecords.AsNoTracking()
                .CountAsync(a => a.ClassId == id && a.CheckInTime.Year == now.Year && a.CheckInTime.Month == now.Month, ct),
            RecentHistory = await _db.ClassEnrollmentHistories.AsNoTracking()
                .Where(h => h.FromClassId == id || h.ToClassId == id)
                .OrderByDescending(h => h.CreatedAt).Take(10)
                .Select(h => new ClassHistoryRowViewModel
                {
                    Id = h.Id, MemberId = h.MemberId,
                    MemberName = h.Member != null ? h.Member.FullName : "?",
                    FromClassName = h.FromClass != null ? h.FromClass.Name : null,
                    ToClassName = h.ToClass != null ? h.ToClass.Name : null,
                    Action = h.Action, Note = h.Note, CreatedAt = h.CreatedAt
                }).ToListAsync(ct),
            Search = search,
            Sort = sort
        };

        var others = await _db.ClassSchedules.AsNoTracking()
            .Where(x => x.Id != id && x.Status == ClassStatus.Active)
            .OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.ClassCode }).ToListAsync(ct);
        vm.TransferTargetOptions = others.Select(x => new SelectListItem
        {
            Value = x.Id.ToString(),
            Text = string.IsNullOrWhiteSpace(x.ClassCode) ? x.Name : $"{x.Name} ({x.ClassCode})"
        }).ToList();
        return View(vm);
    }

    // ---------------- Xếp võ sinh vào lớp ----------------
    [HttpGet("assign/{id:int}")]
    public async Task<IActionResult> Assign(int id, string? search = null, string? memberStatus = null, string? packageCategory = null, int page = 1, CancellationToken ct = default)
    {
        var c = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return NotFound();
        var vm = await BuildAssignVmAsync(c, search, memberStatus, packageCategory, page, ct);
        return View(vm);
    }

    [HttpPost("assign/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, List<int> memberIds,
        string? search = null, string? memberStatus = null, string? packageCategory = null, CancellationToken ct = default)
    {
        var c = await _db.ClassSchedules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return NotFound();

        if (memberIds == null || memberIds.Count == 0)
        {
            TempData["ClassError"] = "Vui lòng chọn ít nhất một võ sinh để xếp lớp.";
            return RedirectToAction(nameof(Assign), new { id, search, memberStatus, packageCategory });
        }
        if (c.Status != ClassStatus.Active)
        {
            TempData["ClassError"] = $"Lớp “{c.Name}” đang ở trạng thái {ClassStatus.Label(c.Status)}, không thể xếp thêm võ sinh.";
            return RedirectToAction(nameof(Assign), new { id, search, memberStatus, packageCategory });
        }

        memberIds = memberIds.Distinct().ToList();
        var now = TimeHelper.NowVN();

        // Chống race condition: khóa hàng [ClassSchedules] đích (UPDLOCK, HOLDLOCK)
        // TRONG transaction Serializable, rồi kiểm tra lại sĩ số/tâm trạng Active
        // NGAY BÊN TRONG khóa. Request đồng thời xếp vào cùng lớp sẽ chờ ở khóa này
        // và đọc được sĩ số đã cập nhật, nên không thể vượt Capacity. Với mỗi võ
        // sinh, filtered unique index trên (MemberId) WHERE Status='Active' là
        // lớp bảo vệ cuối ở tầng DB (xử lý ở catch bên dưới).
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            ClassSchedule? lockedClass;
            if (_db.Database.IsSqlServer())
            {
                lockedClass = await _db.ClassSchedules
                    .FromSqlInterpolated($"SELECT * FROM [ClassSchedules] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}")
                    .AsNoTracking()
                    .FirstOrDefaultAsync(ct);
            }
            else
            {
                lockedClass = await _db.ClassSchedules.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == id, ct);
            }
            if (lockedClass == null) return NotFound();
            if (lockedClass.Status != ClassStatus.Active)
            {
                TempData["ClassError"] = $"Lớp “{lockedClass.Name}” đang ở trạng thái {ClassStatus.Label(lockedClass.Status)}, không thể xếp thêm võ sinh.";
                await tx.RollbackAsync(ct);
                return RedirectToAction(nameof(Assign), new { id, search, memberStatus, packageCategory });
            }

            var validMemberIds = new List<int>();
            foreach (var memberId in memberIds)
            {
                var alreadyActive = await _db.ClassEnrollments
                    .AnyAsync(e => e.MemberId == memberId && e.Status == "Active", ct);
                if (alreadyActive) continue;
                var memberExists = await _db.Members.AnyAsync(m => m.Id == memberId && !m.IsDeleted, ct);
                if (!memberExists) continue;
                var hasActivePackage = await _db.MemberSubscriptions
                    .AnyAsync(s => s.MemberId == memberId && s.Status == SubscriptionStatus.Active && s.EndDate >= now && s.RemainingSessions > 0, ct);
                if (!hasActivePackage) continue;
                validMemberIds.Add(memberId);
            }

            var enrolledCount = await _db.ClassEnrollments.CountAsync(e => e.ClassId == id && e.Status == "Active", ct);
            if (lockedClass.Capacity.HasValue && enrolledCount + validMemberIds.Count > lockedClass.Capacity.Value)
            {
                TempData["ClassError"] = $"Lớp đã đầy: hiện có {enrolledCount}/{lockedClass.Capacity.Value} võ sinh, chỉ còn {Math.Max(0, lockedClass.Capacity.Value - enrolledCount)} chỗ nhưng có {validMemberIds.Count} võ sinh đủ điều kiện được chọn. Vui lòng tải lại trang và thử lại.";
                await tx.RollbackAsync(ct);
                return RedirectToAction(nameof(Assign), new { id, search, memberStatus, packageCategory });
            }

            foreach (var memberId in validMemberIds)
            {
                _db.ClassEnrollments.Add(new ClassEnrollment
                {
                    ClassId = id, MemberId = memberId, Status = "Active",
                    EnrolledAt = now, EnrolledBy = Actor
                });
                _db.ClassEnrollmentHistories.Add(new ClassEnrollmentHistory
                {
                    MemberId = memberId, ToClassId = id, Action = "Enrolled",
                    PerformedBy = Actor, CreatedAt = now
                });
            }
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            var rejectedCount = memberIds.Count - validMemberIds.Count;
            await _audit.LogAsync("class-enroll", "ClassSchedule", id.ToString(), $"added={validMemberIds.Count}");
            if (validMemberIds.Count > 0)
            {
                await NotifyCoachAsync(lockedClass, "Có võ sinh mới được xếp vào lớp",
                    $"Lớp “{lockedClass.Name}” vừa được xếp thêm {validMemberIds.Count} võ sinh.",
                    $"/coach/class-detail/{id}", ct);
            }

            TempData["ClassSuccess"] = validMemberIds.Count > 0
                ? $"Đã xếp {validMemberIds.Count} võ sinh vào lớp “{lockedClass.Name}”."
                : "Không xếp được võ sinh nào — tất cả đều đã thuộc một lớp khác.";
            if (rejectedCount > 0)
                TempData["ClassError"] = $"{rejectedCount} võ sinh bị bỏ qua vì đã thuộc một lớp, không tồn tại, hoặc hết gói tập.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (DbUpdateException ex) when (IsEnrollmentConcurrencyConflict(ex))
        {
            await tx.RollbackAsync(ct);
            TempData["ClassError"] = "Một nhân viên khác vừa thay đổi xếp lớp (võ sinh đã được xếp vào lớp khác hoặc lớp đã đầy). Vui lòng tải lại trang và thử lại.";
            return RedirectToAction(nameof(Assign), new { id, search, memberStatus, packageCategory });
        }
        catch (Exception ex) when (IsEnrollmentConcurrencyConflict(ex))
        {
            await tx.RollbackAsync(ct);
            TempData["ClassError"] = "Hệ thống đang bận do nhiều người cùng xếp lớp. Vui lòng tải lại trang và thử lại.";
            return RedirectToAction(nameof(Assign), new { id, search, memberStatus, packageCategory });
        }
    }

    // ---------------- Chuyển lớp / Gỡ khỏi lớp ----------------
    [HttpPost("transfer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Transfer(int enrollmentId, int targetClassId, string? note = null, CancellationToken ct = default)
    {
        var enrollment = await _db.ClassEnrollments.FirstOrDefaultAsync(e => e.Id == enrollmentId && e.Status == "Active", ct);
        if (enrollment == null) { TempData["ClassError"] = "Không tìm thấy võ sinh đang học trong lớp."; return RedirectToAction(nameof(Index)); }
        var fromId = enrollment.ClassId;
        if (targetClassId == fromId) { TempData["ClassError"] = "Lớp đích phải khác lớp hiện tại."; return RedirectToAction(nameof(Details), new { id = fromId }); }

        // Chống race condition khi chuyển lớp: khóa hàng lớp đích và kiểm tra lại
        // sĩ số + enrollment Active NGAY BÊN TRONG Serializable transaction.
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
        ClassSchedule? target;
        if (_db.Database.IsSqlServer())
        {
            target = await _db.ClassSchedules
                .FromSqlInterpolated($"SELECT * FROM [ClassSchedules] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {targetClassId}")
                .AsNoTracking()
                .FirstOrDefaultAsync(ct);
        }
        else
        {
            target = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == targetClassId, ct);
        }
        if (target == null || target.Status != ClassStatus.Active)
        {
            TempData["ClassError"] = "Lớp đích không tồn tại hoặc đang ngừng hoạt động.";
            await tx.RollbackAsync(ct);
            return RedirectToAction(nameof(Details), new { id = fromId });
        }
        var stillActive = await _db.ClassEnrollments
            .AnyAsync(e => e.Id == enrollmentId && e.Status == "Active", ct);
        if (!stillActive)
        {
            TempData["ClassError"] = "Võ sinh này đã được xử lý bởi nhân viên khác. Vui lòng tải lại trang và thử lại.";
            await tx.RollbackAsync(ct);
            return RedirectToAction(nameof(Details), new { id = fromId });
        }
        var targetCount = await _db.ClassEnrollments.CountAsync(e => e.ClassId == targetClassId && e.Status == "Active", ct);
        if (target.Capacity.HasValue && targetCount >= target.Capacity.Value)
        {
            TempData["ClassError"] = $"Lớp đích “{target.Name}” đã đạt sĩ số tối đa ({targetCount}/{target.Capacity.Value}).";
            await tx.RollbackAsync(ct);
            return RedirectToAction(nameof(Details), new { id = fromId });
        }

        enrollment.Status = "Transferred";
        enrollment.EndedAt = TimeHelper.NowVN();
        _db.ClassEnrollments.Add(new ClassEnrollment
        {
            ClassId = targetClassId, MemberId = enrollment.MemberId, Status = "Active",
            EnrolledAt = TimeHelper.NowVN(), EnrolledBy = Actor
        });
        _db.ClassEnrollmentHistories.Add(new ClassEnrollmentHistory
        {
            MemberId = enrollment.MemberId, FromClassId = fromId, ToClassId = targetClassId,
            Action = "Transferred", Note = note, PerformedBy = Actor, CreatedAt = TimeHelper.NowVN()
        });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        }
        catch (Exception ex) when (IsEnrollmentConcurrencyConflict(ex))
        {
            await tx.RollbackAsync(ct);
            TempData["ClassError"] = "Một nhân viên khác vừa thay đổi xếp lớp (lớp đích đã đầy hoặc võ sinh đã được xử lý). Vui lòng tải lại trang và thử lại.";
            return RedirectToAction(nameof(Details), new { id = fromId });
        }
        await _audit.LogAsync("class-transfer", "ClassEnrollment", enrollment.Id.ToString(), $"{fromId}->{targetClassId}");
        {
            var memberName = await _db.Members.AsNoTracking()
                .Where(m => m.Id == enrollment.MemberId)
                .Select(m => m.FullName)
                .FirstOrDefaultAsync(ct);
            var fromClass = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == fromId, ct);
            if (fromClass != null)
            {
                await NotifyCoachAsync(fromClass, "Võ sinh đã rời lớp",
                    $"Võ sinh {memberName} đã được chuyển khỏi lớp “{fromClass.Name}”.",
                    $"/coach/class-detail/{fromId}", ct);
            }
            var targetClass = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == targetClassId, ct);
            if (targetClass != null)
            {
                await NotifyCoachAsync(targetClass, "Có võ sinh mới được xếp vào lớp",
                    $"Võ sinh {memberName} vừa được xếp vào lớp “{targetClass.Name}”.",
                    $"/coach/class-detail/{targetClassId}", ct);
            }
        }
        TempData["ClassSuccess"] = "Đã chuyển võ sinh sang lớp mới.";
        return RedirectToAction(nameof(Details), new { id = targetClassId });
    }

    [HttpPost("remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int enrollmentId, string? note = null, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var classIdForRedirect = 0;
        try
        {
            var enrollment = await _db.ClassEnrollments.FirstOrDefaultAsync(e => e.Id == enrollmentId && e.Status == "Active", ct);
            if (enrollment == null)
            {
                TempData["ClassError"] = "Võ sinh không còn trong lớp (có thể đã được xử lý bởi nhân viên khác). Vui lòng tải lại trang.";
                await tx.RollbackAsync(ct);
                return RedirectToAction(nameof(Index));
            }
            var classId = enrollment.ClassId;
            classIdForRedirect = classId;
            enrollment.Status = "Removed";
            enrollment.EndedAt = TimeHelper.NowVN();
            _db.ClassEnrollmentHistories.Add(new ClassEnrollmentHistory
            {
                MemberId = enrollment.MemberId, FromClassId = classId, Action = "Removed",
                Note = note, PerformedBy = Actor, CreatedAt = TimeHelper.NowVN()
            });
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await _audit.LogAsync("class-remove", "ClassEnrollment", enrollment.Id.ToString(), $"from={classId}");
        }
        catch (Exception ex) when (IsEnrollmentConcurrencyConflict(ex))
        {
            await tx.RollbackAsync(ct);
            TempData["ClassError"] = "Một nhân viên khác vừa thay đổi xếp lớp. Vui lòng tải lại trang và thử lại.";
            return RedirectToAction(nameof(Index));
        }
        TempData["ClassSuccess"] = "Đã gỡ võ sinh khỏi lớp. Lịch sử thay đổi vẫn được lưu.";
        return RedirectToAction(nameof(Details), new { id = classIdForRedirect });
    }


    [HttpGet("history/{memberId:int}")]
    public async Task<IActionResult> History(int memberId, CancellationToken ct = default)
    {
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == memberId, ct);
        if (member == null) return NotFound();
        var rows = await _db.ClassEnrollmentHistories.AsNoTracking()
            .Where(h => h.MemberId == memberId).OrderByDescending(h => h.CreatedAt)
            .Select(h => new ClassHistoryRowViewModel
            {
                Id = h.Id, MemberId = h.MemberId, MemberName = member.FullName,
                FromClassName = h.FromClass != null ? h.FromClass.Name : null,
                ToClassName = h.ToClass != null ? h.ToClass.Name : null,
                Action = h.Action, Note = h.Note, CreatedAt = h.CreatedAt
            }).ToListAsync(ct);
        ViewBag.MemberName = member.FullName;
        return View(rows);
    }

    // ---------------- Helpers ----------------
    private async Task<AssignMembersViewModel> BuildAssignVmAsync(ClassSchedule c, string? search, string? memberStatus, string? packageCategory, int page, CancellationToken ct)
    {
        var now = TimeHelper.NowVN();
        var query = _db.Members.AsNoTracking().Where(m => !m.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(m => m.FullName.Contains(s)
                || (m.Phone != null && m.Phone.Contains(s))
                || (m.UserId != null && m.UserId.Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(memberStatus))
        {
            // Lọc theo gói: active = còn gói hiệu lực; inactive = hết gói; all bỏ qua
            if (memberStatus == "active")
                query = query.Where(m => _db.MemberSubscriptions.Any(sub => sub.MemberId == m.Id && sub.Status == SubscriptionStatus.Active && sub.EndDate >= now && sub.RemainingSessions > 0));
            else if (memberStatus == "inactive")
                query = query.Where(m => !_db.MemberSubscriptions.Any(sub => sub.MemberId == m.Id && sub.Status == SubscriptionStatus.Active && sub.EndDate >= now && sub.RemainingSessions > 0));
        }
        if (!string.IsNullOrWhiteSpace(packageCategory))
            query = query.Where(m => _db.MemberSubscriptions.Any(sub => sub.MemberId == m.Id && sub.Status == SubscriptionStatus.Active && sub.Package != null && sub.Package.Name == packageCategory));

        var candidates = await PagedList<AssignableMemberRowViewModel>.CreateAsync(
            query.OrderBy(m => m.FullName).Select(m => new AssignableMemberRowViewModel
            {
                MemberId = m.Id,
                FullName = m.FullName,
                Phone = m.Phone,
                AvatarUrl = m.AvatarUrl,
                MemberCode = m.Id.ToString("D6"),
                MembershipStatus = m.Role ?? "",
                CurrentClassName = _db.ClassEnrollments
                    .Where(e => e.MemberId == m.Id && e.Status == "Active")
                    .Select(e => e.ClassSchedule != null ? e.ClassSchedule.Name : null).FirstOrDefault(),
                IsInThisClass = _db.ClassEnrollments.Any(e => e.MemberId == m.Id && e.ClassId == c.Id && e.Status == "Active"),
                HasActivePackage = _db.MemberSubscriptions.Any(sub => sub.MemberId == m.Id && sub.Status == SubscriptionStatus.Active && sub.EndDate >= now && sub.RemainingSessions > 0),
                CurrentPackageName = _db.MemberSubscriptions
                    .Where(sub => sub.MemberId == m.Id && sub.Status == SubscriptionStatus.Active)
                    .OrderByDescending(sub => sub.EndDate)
                    .Select(sub => sub.Package != null ? sub.Package.Name : null).FirstOrDefault(),
                PackageExpiresAt = _db.MemberSubscriptions
                    .Where(sub => sub.MemberId == m.Id && sub.Status == SubscriptionStatus.Active)
                    .OrderByDescending(sub => sub.EndDate)
                    .Select(sub => (DateTime?)sub.EndDate).FirstOrDefault()
            }), page, 12, ct);

        var packageOptions = await _db.TrainingPackages.AsNoTracking()
            .Where(p => p.IsActive).Select(p => p.Name).Distinct().OrderBy(x => x).ToListAsync(ct);

        return new AssignMembersViewModel
        {
            ClassId = c.Id, ClassName = c.Name, ClassCode = c.ClassCode,
            Capacity = c.Capacity, Status = c.Status,
            EnrolledCount = await _db.ClassEnrollments.AsNoTracking().CountAsync(e => e.ClassId == c.Id && e.Status == "Active", ct),
            Search = search, MemberStatus = memberStatus, PackageCategory = packageCategory,
            Candidates = candidates,
            PackageOptions = packageOptions.Select(p => new SelectListItem { Value = p ?? "", Text = p ?? "", Selected = p == packageCategory }).ToList()
        };
    }

    private async Task ValidateClassInputAsync(ClassInputViewModel model, int? excludeId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(model.ClassCode))
        {
            var code = model.ClassCode.Trim().ToUpperInvariant();
            var exists = await _db.ClassSchedules.AnyAsync(c => c.ClassCode == code && (excludeId == null || c.Id != excludeId), ct);
            if (exists) ModelState.AddModelError(nameof(model.ClassCode), "Mã lớp này đã tồn tại. Vui lòng chọn mã khác.");
        }
        if (model.Capacity.HasValue && excludeId.HasValue)
        {
            var enrolled = await _db.ClassEnrollments.CountAsync(e => e.ClassId == excludeId.Value && e.Status == "Active", ct);
            if (model.Capacity.Value < enrolled)
                ModelState.AddModelError(nameof(model.Capacity), $"Sĩ số tối đa không được nhỏ hơn sĩ số hiện tại ({enrolled}).");
        }
        if (!string.IsNullOrWhiteSpace(model.CoachUserId) && model.CoachUserId != "manual")
        {
            var user = await _userManager.FindByIdAsync(model.CoachUserId);
            if (user == null || !await _userManager.IsInRoleAsync(user, CoachRole))
                ModelState.AddModelError(nameof(model.CoachUserId), "HLV được phân công phải là tài khoản có quyền HLV.");
            else if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow)
                ModelState.AddModelError(nameof(model.CoachUserId), "HLV được phân công đã bị khóa tài khoản.");
        }
        if (model.EndTime <= model.StartTime)
            ModelState.AddModelError(nameof(model.EndTime), "Giờ kết thúc phải sau giờ bắt đầu.");
        if (model.EndTime > model.StartTime && ModelState.IsValid && model.SelectedDays.Count > 0)
        {
            // Chồng lịch theo NGÀY THẬT (mẫu hằng tháng + ngoại lệ) và chồng giờ trong ngày.
            // So sánh TimeSpan chỉ làm trong bộ nhớ (SQLite không dịch được).
            var from = new DateTime(model.PickerYear, model.PickerMonth, 1).AddMonths(-1);
            var to = from.AddMonths(4);
            var wantedDays = new HashSet<int>(model.SelectedDays);
            List<ClassSchedule> candidates;
            string coachKey;
            if (!string.IsNullOrWhiteSpace(model.CoachUserId) && model.CoachUserId != "manual")
            {
                coachKey = model.CoachUserId;
                candidates = await _db.ClassSchedules.AsNoTracking()
                    .Include(s => s.MonthOverrides)
                    .Where(s => s.CoachUserId == coachKey
                        && (excludeId == null || s.Id != excludeId.Value))
                    .ToListAsync(ct);
            }
            else if (!string.IsNullOrWhiteSpace(model.CoachName))
            {
                var coachName = model.CoachName.Trim();
                coachKey = coachName;
                candidates = await _db.ClassSchedules.AsNoTracking()
                    .Include(s => s.MonthOverrides)
                    .Where(s => s.CoachName == coachName
                        && (excludeId == null || s.Id != excludeId.Value))
                    .ToListAsync(ct);
            }
            else
            {
                candidates = new List<ClassSchedule>();
                coachKey = "";
            }

            var overlaps = new List<string>();
            foreach (var other in candidates)
            {
                if (!(other.StartTime < model.EndTime && model.StartTime < other.EndTime)) continue;
                var otherDayNumbers = new HashSet<int>();
                for (var cursor = from; cursor <= to; cursor = cursor.AddMonths(1))
                {
                    foreach (var d in ClassScheduleDates.SessionDatesInMonth(other, cursor.Year, cursor.Month, other.MonthOverrides))
                        otherDayNumbers.Add(d.Day);
                }
                // Lớp cũ chưa có mẫu ngày: coi theo thứ hiển thị như trước.
                if (otherDayNumbers.Count == 0 && string.IsNullOrWhiteSpace(other.MonthDayPattern))
                {
                    if (wantedDays.Any(day =>
                    {
                        var dt = new DateTime(model.PickerYear, model.PickerMonth, Math.Min(day, DateTime.DaysInMonth(model.PickerYear, model.PickerMonth)));
                        return dt.DayOfWeek == other.DayOfWeek;
                    }))
                    {
                        overlaps.Add(other.Name);
                    }
                    continue;
                }
                if (wantedDays.Overlaps(otherDayNumbers)) overlaps.Add(other.Name);
            }
            if (overlaps.Count > 0)
            {
                var field = string.IsNullOrWhiteSpace(model.CoachUserId) ? nameof(model.CoachName) : nameof(model.CoachUserId);
                ModelState.AddModelError(field,
                    $"HLV đang có lớp khác trùng lịch: {string.Join(", ", overlaps.Distinct().Take(3).Select(n => $"“{n}”"))}.");
            }
        }
    }

    private async Task FillFormOptionsAsync(ClassInputViewModel model, CancellationToken ct)
    {
        model.DisciplineOptions = ClassDiscipline.Options(model.Discipline).ToList();
        model.DayOptions = Enum.GetValues<DayOfWeek>()
            .Select(d => new SelectListItem { Value = d.ToString(), Text = ClassListItemViewModel.DayLabel(d), Selected = d == model.DayOfWeek }).ToList();
        model.StatusOptions = new List<SelectListItem>
        {
            new() { Value = ClassStatus.Active, Text = "Đang hoạt động", Selected = model.Status == ClassStatus.Active },
            new() { Value = ClassStatus.Suspended, Text = "Tạm ngưng", Selected = model.Status == ClassStatus.Suspended },
            new() { Value = ClassStatus.Ended, Text = "Đã kết thúc", Selected = model.Status == ClassStatus.Ended }
        };

        var coaches = await _userManager.GetUsersInRoleAsync(CoachRole);
        model.CoachOptions = coaches
            .OrderBy(u => u.UserName)
            .Select(u => new SelectListItem { Value = u.Id, Text = u.UserName ?? u.Id, Selected = u.Id == model.CoachUserId })
            .ToList();
        if (!string.IsNullOrWhiteSpace(model.CoachName))
            model.CoachOptions.Add(new SelectListItem { Value = "manual", Text = $"Nhập tay: {model.CoachName}", Selected = model.CoachUserId == "manual" });

        var locations = await _db.ClubLocations.AsNoTracking().Where(l => l.IsActive)
            .OrderBy(l => l.Name).Select(l => new { l.Id, l.Name }).ToListAsync(ct);
        model.LocationOptions = locations.Select(l => new SelectListItem
        {
            Value = l.Id.ToString(), Text = l.Name, Selected = model.ClubLocationId == l.Id
        }).ToList();
    }

    private async Task<string?> ResolveCoachNameAsync(string? coachUserId, string? manualName, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(coachUserId) && coachUserId != "manual")
        {
            var user = await _userManager.FindByIdAsync(coachUserId);
            if (user != null) return user.UserName;
        }
        return string.IsNullOrWhiteSpace(manualName) ? null : manualName.Trim();
    }

    private static string NormalizeStatus(string? s) => s switch
    {
        ClassStatus.Suspended => ClassStatus.Suspended,
        ClassStatus.Ended => ClassStatus.Ended,
        _ => ClassStatus.Active
    };

    // Chống race khi xếp/chuyển/gỡ lớp: khóa hàng đích (UPDLOCK, HOLDLOCK) trong
    // transaction Serializable rồi kiểm tra lại sĩ số + Active NGAY BÊN TRONG khóa.
    // Request đồng thời chờ ở khóa này và đọc được trạng thái đã commit. Filtered
    // unique index (MemberId) WHERE Status='Active' là lớp bảo vệ cuối ở tầng DB.
    private static bool IsEnrollmentConcurrencyConflict(Exception ex)
    {
        if (ex is DbUpdateConcurrencyException) return true;
        for (Exception? e = ex; e != null; e = e.InnerException)
        {
            if (e is SqlException sqlEx)
            {
                foreach (SqlError err in sqlEx.Errors)
                {
                    if (err.Number is 1205 or 1222 or 2601 or 2627) return true;
                }
            }
            else if (e is DbUpdateException && e.InnerException is SqlException dbEx)
            {
                foreach (SqlError err in dbEx.Errors)
                {
                    if (err.Number is 1205 or 1222 or 2601 or 2627) return true;
                }
            }
        }
        return false;
    }
}
