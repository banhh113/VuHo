using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Models;
using CLBVo.ViewModels;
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

    public AdminCoachSchedulesController(AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var schedules = await _db.ClassSchedules
            .AsNoTracking()
            .ToListAsync(HttpContext.RequestAborted);

        return View(schedules
            .OrderBy(schedule => ((int)schedule.DayOfWeek + 6) % 7)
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

        _db.ClassSchedules.Add(new ClassSchedule
        {
            Name = model.Name.Trim(),
            // Ngày là nguồn chính; thứ luôn suy ra từ ngày để lịch tuần khớp.
            StartDate = model.StartDate!.Value.Date,
            DayOfWeek = model.StartDate.Value.DayOfWeek,
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            CoachName = coachName,
            // Bắt buộc lưu CoachUserId: trang /coach lọc lớp theo trường này,
            // chỉ lưu CoachName thì HLV không thấy lớp được giao.
            CoachUserId = model.CoachUserId,
            Capacity = model.Capacity,
            IsActive = model.IsActive
        });

        await _db.SaveChangesAsync(HttpContext.RequestAborted);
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

        var model = new CoachScheduleInputModel
        {
            Id = schedule.Id,
            Name = schedule.Name,
            // Lớp cũ chỉ có thứ: suy ngày gần nhất (tuần này) đúng thứ đó để
            // mở form sửa không bị thiếu ngày.
            StartDate = schedule.StartDate ?? NearestDateForDay(schedule.DayOfWeek),
            DayOfWeek = schedule.DayOfWeek,
            StartTime = schedule.StartTime,
            EndTime = schedule.EndTime,
            CoachUserId = selectedCoachId ?? "",
            Capacity = schedule.Capacity,
            IsActive = schedule.IsActive
        };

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

        schedule.Name = model.Name.Trim();
        schedule.StartDate = model.StartDate!.Value.Date;
        schedule.DayOfWeek = model.StartDate.Value.DayOfWeek;
        schedule.StartTime = model.StartTime;
        schedule.EndTime = model.EndTime;
        schedule.CoachName = coachName;
        schedule.CoachUserId = model.CoachUserId;
        schedule.Capacity = model.Capacity;
        schedule.IsActive = model.IsActive;

        await _db.SaveChangesAsync(HttpContext.RequestAborted);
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

    private static DateTime NearestDateForDay(DayOfWeek day)
    {
        var today = DateTime.Today;
        var delta = ((int)day - (int)today.DayOfWeek + 7) % 7;
        return today.AddDays(delta);
    }

    private sealed record CoachAccount(string UserId, string DisplayName);
}
