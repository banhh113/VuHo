using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using CLBVo.ViewModels.AdminClasses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("training-management")]
[Route("admin/coach-schedules")]
public class AdminCoachSchedulesController : Controller
{
    private const string CoachRole = "Coach";
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly INotificationService? _notifications;

    public AdminCoachSchedulesController(AppDbContext db, UserManager<IdentityUser> userManager, INotificationService? notifications = null)
    {
        _db = db;
        _userManager = userManager;
        _notifications = notifications;
    }

    /// <summary>Thông báo riêng cho đúng HLV được phân công (mở /coach/schedule) — HLV không nhận thông báo khu quản trị.</summary>
    private async Task NotifyCoachAsync(string? coachUserId, string title, string body, string url)
    {
        if (_notifications == null || string.IsNullOrWhiteSpace(coachUserId)) return;
        try
        {
            await _notifications.NotifyUserAsync(coachUserId, title, body, url, HttpContext.RequestAborted);
        }
        catch
        {
            // Thông báo lỗi không được làm hỏng thao tác phân công chính.
        }
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var schedules = await _db.ClassSchedules
            .AsNoTracking()
            .Include(s => s.MonthOverrides)
            .ToListAsync(HttpContext.RequestAborted);

        var today = DateTime.Today;
        return View(schedules
            .OrderBy(schedule =>
            {
                // Sắp xếp theo buổi học kế tiếp nếu lớp đã có mẫu ngày; lớp cũ theo thứ như trước.
                var next = string.IsNullOrWhiteSpace(schedule.MonthDayPattern)
                    ? (DateTime?)null
                    : ClassScheduleDates.NextSessionDate(schedule, today, schedule.MonthOverrides);
                return next ?? DateTime.MaxValue.AddDays(((int)schedule.DayOfWeek + 6) % 7);
            })
            .ThenBy(schedule => schedule.StartTime)
            .ThenBy(schedule => schedule.EndTime)
            .ThenBy(schedule => schedule.Name)
            .ToList());
    }

    [HttpGet("create")]
    public async Task<IActionResult> Create()
    {
        var model = new CoachScheduleInputModel();
        await SetFormOptionsAsync(model.CoachUserId, model.DayOfWeek);
        return View(model);
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CoachScheduleInputModel model)
    {
        string? coachName = null;
        if (ModelState.IsValid)
        {
            coachName = await FindCoachDisplayNameAsync(model.CoachUserId);
            if (coachName == null)
            {
                ModelState.AddModelError(nameof(model.CoachUserId), "Chỉ có thể phân công tài khoản có role HLV.");
            }
        }

        if (!ModelState.IsValid || coachName == null)
        {
            await SetFormOptionsAsync(model.CoachUserId, model.DayOfWeek);
            return View(model);
        }

        var entity = new ClassSchedule
        {
            Name = model.Name.Trim(),
            // Ngày là nguồn chính: mẫu ngày lặp mỗi tháng; thứ chỉ để hiển thị
            // (đồng bộ từ ngày học đầu tiên của mẫu).
            StartDate = model.StartDate!.Value.Date,
            MonthDayPattern = ClassScheduleDates.FormatPattern(model.SelectedDays),
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            CoachName = coachName,
            // Bắt buộc lưu CoachUserId: trang /coach lọc lớp theo trường này,
            // chỉ lưu CoachName thì HLV không thấy lớp được giao.
            CoachUserId = model.CoachUserId,
            Capacity = model.Capacity,
            IsActive = model.IsActive
        };
        ClassScheduleDates.SyncDisplayWeekday(entity);
        _db.ClassSchedules.Add(entity);

        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        // "Đặt cho các tháng khác giống nhau" (mặc định tích): ngoại lệ cho 3 tháng
        // quanh tháng bắt đầu để sau này sửa riêng 1 tháng không đổi tháng khác.
        if (model.ApplyToOtherMonths)
        {
            ClassMonthOverrideApplier.Apply(_db, entity.Id,
                model.StartDate.Value.Year, model.StartDate.Value.Month,
                model.SelectedDays, applyToOtherMonths: true);
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
        }

        await NotifyCoachAsync(entity.CoachUserId, "Bạn được phân công lịch dạy mới",
            $"Bạn được phân công lớp “{entity.Name}” — {ClassScheduleDates.Describe(entity)}.",
            "/coach/schedule");
        TempData["Success"] = "Đã thêm lịch dạy HLV.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("edit/{id:int}")]
    public async Task<IActionResult> Edit(int id)
    {
        var schedule = await _db.ClassSchedules
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (schedule == null) return NotFound();

        var coaches = await GetCoachAccountsAsync();
        var nameMatches = coaches.Where(coach =>
            string.Equals(coach.DisplayName, schedule.CoachName, StringComparison.OrdinalIgnoreCase)).ToList();
        var selectedCoachId = nameMatches.Count == 1 ? nameMatches[0].UserId : null;

        var today = DateTime.Today;
        var currentMonthOverride = await _db.ClassScheduleMonthOverrides.AsNoTracking()
            .FirstOrDefaultAsync(o => o.ClassScheduleId == schedule.Id
                && o.MonthStart == new DateTime(today.Year, today.Month, 1), HttpContext.RequestAborted);
        var model = new CoachScheduleInputModel
        {
            Id = schedule.Id,
            Name = schedule.Name,
            // Lớp cũ chưa có mẫu ngày: suy các ngày trong tháng này từ thứ cũ
            // để mở form sửa không bị thiếu dữ liệu.
            StartDate = schedule.StartDate ?? today,
            SelectedDays = ClassScheduleDates.ParsePattern(currentMonthOverride?.DayPattern ?? schedule.MonthDayPattern),
            PickerYear = today.Year,
            PickerMonth = today.Month,
            ApplyToOtherMonths = true,
            DayOfWeek = schedule.DayOfWeek,
            StartTime = schedule.StartTime,
            EndTime = schedule.EndTime,
            CoachUserId = !string.IsNullOrWhiteSpace(schedule.CoachUserId)
                ? schedule.CoachUserId
                : selectedCoachId ?? "",
            Capacity = schedule.Capacity,
            IsActive = schedule.IsActive
        };
        if (model.SelectedDays.Count == 0)
        {
            model.SelectedDays = AllDaysOfWeekdayInMonth(schedule.DayOfWeek, today.Year, today.Month);
        }

        await SetFormOptionsAsync(model.CoachUserId, model.DayOfWeek, coaches);
        return View(model);
    }

    [HttpPost("edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CoachScheduleInputModel model)
    {
        if (id != model.Id) return NotFound();

        var schedule = await _db.ClassSchedules
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (schedule == null) return NotFound();

        string? coachName = null;
        if (ModelState.IsValid)
        {
            coachName = await FindCoachDisplayNameAsync(model.CoachUserId);
            if (coachName == null)
            {
                ModelState.AddModelError(nameof(model.CoachUserId), "Chỉ có thể phân công tài khoản có role HLV.");
            }
        }

        if (!ModelState.IsValid || coachName == null)
        {
            await SetFormOptionsAsync(model.CoachUserId, model.DayOfWeek);
            return View(model);
        }

        var previousCoachUserId = schedule.CoachUserId;
        var previousPattern = schedule.MonthDayPattern;
        var previousStart = schedule.StartTime;
        var previousEnd = schedule.EndTime;
        var previousActive = schedule.IsActive;

        schedule.Name = model.Name.Trim();
        schedule.StartDate = model.StartDate!.Value.Date;
        schedule.MonthDayPattern = ClassScheduleDates.FormatPattern(model.SelectedDays);
        ClassScheduleDates.SyncDisplayWeekday(schedule);
        schedule.StartTime = model.StartTime;
        schedule.EndTime = model.EndTime;
        schedule.CoachName = coachName;
        schedule.CoachUserId = model.CoachUserId;
        schedule.Capacity = model.Capacity;
        schedule.IsActive = model.IsActive;

        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        // Ngoại lệ tháng: tích thì áp cho 3 tháng quanh tháng bắt đầu; bỏ tích chỉ
        // đổi tháng đó, các tháng khác giữ nguyên.
        ClassMonthOverrideApplier.Apply(_db, schedule.Id,
            model.StartDate.Value.Year, model.StartDate.Value.Month,
            model.SelectedDays, model.ApplyToOtherMonths);
        await _db.SaveChangesAsync(HttpContext.RequestAborted);

        if (!string.IsNullOrWhiteSpace(previousCoachUserId) && previousCoachUserId != schedule.CoachUserId)
        {
            await NotifyCoachAsync(previousCoachUserId, "Đã thay đổi phân công lịch",
                $"Bạn không còn phụ trách lớp “{schedule.Name}”. Liên hệ quản trị nếu cần hỗ trợ.",
                "/coach/classes");
        }
        if (!string.IsNullOrWhiteSpace(schedule.CoachUserId)
            && (previousCoachUserId != schedule.CoachUserId
                || previousPattern != schedule.MonthDayPattern
                || previousStart != schedule.StartTime
                || previousEnd != schedule.EndTime
                || previousActive != schedule.IsActive))
        {
            await NotifyCoachAsync(schedule.CoachUserId, "Lịch dạy có thay đổi",
                string.IsNullOrWhiteSpace(previousCoachUserId)
                    ? $"Bạn được phân công phụ trách lớp “{schedule.Name}” — {ClassScheduleDates.Describe(schedule)}."
                    : $"Lịch lớp “{schedule.Name}” đã thay đổi thành {ClassScheduleDates.Describe(schedule)}.",
                "/coach/schedule");
        }

        TempData["Success"] = "Đã cập nhật lịch dạy HLV.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("toggle/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id)
    {
        var schedule = await _db.ClassSchedules
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (schedule == null) return NotFound();

        schedule.IsActive = !schedule.IsActive;
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await NotifyCoachAsync(schedule.CoachUserId,
            schedule.IsActive ? "Lịch dạy đã được kích hoạt lại" : "Lịch dạy đã tạm ngừng",
            schedule.IsActive
                ? $"Lớp “{schedule.Name}” đã được kích hoạt lại — {ClassScheduleDates.Describe(schedule)}."
                : $"Lớp “{schedule.Name}” đã tạm ngừng. Liên hệ quản trị nếu cần hỗ trợ.",
            "/coach/schedule");
        TempData["Success"] = schedule.IsActive
            ? "Đã kích hoạt lại lịch dạy."
            : "Đã ngừng lịch dạy; lịch sử đặt chỗ được giữ nguyên.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<string?> FindCoachDisplayNameAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null || !await _userManager.IsInRoleAsync(user, CoachRole))
            return null;
        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow)
            return null;

        var member = await _db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == user.Id, HttpContext.RequestAborted);

        // Chỉ cần tài khoản có role Coach (đã kiểm tra ở trên). KHÔNG bắt
        // buộc hồ sơ Member đúng Category HLV: tài khoản tạo từ Quản lý tài
        // khoản có thể chưa có hồ sơ, và AdminClasses cũng chỉ kiểm tra role.
        // Tên hiển thị ưu tiên họ tên trong hồ sơ nếu có.
        return CoachDisplayName(user, member);
    }

    private async Task<List<CoachAccount>> GetCoachAccountsAsync()
    {
        var users = await _userManager.GetUsersInRoleAsync(CoachRole);
        var userIds = users.Select(user => user.Id).ToArray();
        if (userIds.Length == 0) return new List<CoachAccount>();

        var members = await _db.Members
            .AsNoTracking()
            .Where(member => member.UserId != null && userIds.Contains(member.UserId))
            .OrderBy(member => member.Id)
            .ToListAsync(HttpContext.RequestAborted);

        var memberNames = members
            .Where(member => member.Category is "HLV" or "Trợ giảng")
            .Where(member => member.UserId != null)
            .GroupBy(member => member.UserId!)
            .ToDictionary(group => group.Key, group => group.First().FullName);

        return users
            .Select(user => new CoachAccount(
                user.Id,
                memberNames.TryGetValue(user.Id, out var fullName) && !string.IsNullOrWhiteSpace(fullName)
                    ? fullName
                    : user.Email ?? user.UserName ?? user.Id))
            .OrderBy(coach => coach.DisplayName)
            .ToList();
    }

    private async Task SetFormOptionsAsync(
        string? selectedCoachId,
        DayOfWeek selectedDay,
        List<CoachAccount>? coaches = null)
    {
        coaches ??= await GetCoachAccountsAsync();
        ViewBag.CoachOptions = coaches.Select(coach => new SelectListItem
        {
            Value = coach.UserId,
            Text = coach.DisplayName,
            Selected = coach.UserId == selectedCoachId
        }).ToList();
        ViewBag.DayOptions = Enum.GetValues<DayOfWeek>()
            .OrderBy(day => ((int)day + 6) % 7)
            .Select(day => new SelectListItem
            {
                Value = day.ToString(),
                Text = DayName(day),
                Selected = day == selectedDay
            })
            .ToList();
    }

    private static string CoachDisplayName(IdentityUser user, Member? member) =>
        !string.IsNullOrWhiteSpace(member?.FullName)
            ? member.FullName
            : user.Email ?? user.UserName ?? user.Id;

    private static string DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Thứ 2",
        DayOfWeek.Tuesday => "Thứ 3",
        DayOfWeek.Wednesday => "Thứ 4",
        DayOfWeek.Thursday => "Thứ 5",
        DayOfWeek.Friday => "Thứ 6",
        DayOfWeek.Saturday => "Thứ 7",
        DayOfWeek.Sunday => "Chủ nhật",
        _ => ""
    };

    /// <summary>Lớp cũ (chưa có mẫu ngày): mọi ngày trong tháng rơi đúng thứ cũ — để form sửa có sẵn dữ liệu.</summary>
    private static List<int> AllDaysOfWeekdayInMonth(DayOfWeek day, int year, int month)
    {
        var result = new List<int>();
        for (var d = 1; d <= DateTime.DaysInMonth(year, month); d++)
        {
            if (new DateTime(year, month, d).DayOfWeek == day) result.Add(d);
        }
        return result;
    }

    private sealed record CoachAccount(string UserId, string DisplayName);
}
