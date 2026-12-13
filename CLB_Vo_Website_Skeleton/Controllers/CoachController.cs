using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("coach-schedule")]
[Route("coach")]
public class CoachController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public CoachController(AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("Admin"))
            return RedirectToAction("Index", "AdminCoachSchedules");

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var coach = await _db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(member => member.UserId == user.Id);
        if (coach?.Category is not ("HLV" or "Trợ giảng"))
            return Forbid();
        var coachName = !string.IsNullOrWhiteSpace(coach?.FullName)
            ? coach.FullName
            : user.Email ?? user.UserName ?? user.Id;

        var schedules = await _db.ClassSchedules
            .Where(schedule => (schedule.CoachUserId == user.Id || schedule.CoachName == coachName) && schedule.IsActive)
            .OrderBy(c => c.DayOfWeek)
            .ThenBy(c => c.StartTime)
            .ToListAsync();

        ViewBag.Coach = coach;
        ViewBag.CoachDisplayName = coachName;

        // Sĩ số xếp lớp thật của từng lớp HLV phụ trách (khớp với CoachUserId mới hoặc CoachName cũ).
        var scheduleIds = schedules.Select(s => s.Id).ToList();
        ViewBag.EnrolledCounts = scheduleIds.Any()
            ? await _db.ClassEnrollments.AsNoTracking()
                .Where(e => scheduleIds.Contains(e.ClassId) && e.Status == "Active")
                .GroupBy(e => e.ClassId)
                .ToDictionaryAsync(g => g.Key, g => g.Count())
            : new Dictionary<int, int>();
        ViewBag.MyScheduleIds = scheduleIds;

        ViewBag.TotalStudents = await _db.Members.CountAsync(m => m.Category == "Boxing" || m.Category == "Kickboxing");

        return View(schedules);
    }

    [HttpGet("class-detail/{id}")]
    public async Task<IActionResult> ClassDetail(int id, DateTime? date)
    {
        var schedule = await _db.ClassSchedules.FindAsync(id);
        if (schedule == null) return NotFound();

        if (!User.IsInRole("Admin"))
        {
            var userId = _userManager.GetUserId(User);
            var coach = await _db.Members.AsNoTracking()
                .FirstOrDefaultAsync(member => member.UserId == userId);
            var isAssigned = schedule.CoachUserId == userId
                || (coach?.Category is ("HLV" or "Trợ giảng")
                    && string.Equals(schedule.CoachName, coach.FullName, StringComparison.OrdinalIgnoreCase));
            if (!isAssigned)
                return Forbid();
        }

        IQueryable<ClassBooking> bookingQuery = _db.ClassBookings
            .IgnoreQueryFilters()
            .Include(b => b.Member)
            .Where(b => b.ScheduleId == id && b.Status == BookingStatus.Booked);
        if (date.HasValue)
        {
            var selectedDate = date.Value.Date;
            bookingQuery = bookingQuery.Where(b =>
                b.BookingDate >= selectedDate && b.BookingDate < selectedDate.AddDays(1));
            ViewBag.SelectedDate = selectedDate.ToString("yyyy-MM-dd");
            ViewBag.BookingPeriod = $"ngày {selectedDate:dd/MM/yyyy}";
        }
        else
        {
            var today = TimeHelper.NowVN().Date;
            var startOfWeek = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            bookingQuery = bookingQuery.Where(b =>
                b.BookingDate >= startOfWeek && b.BookingDate < startOfWeek.AddDays(7));
            ViewBag.SelectedDate = "";
            ViewBag.BookingPeriod = "tuần này";
        }

        var bookings = await bookingQuery
            .OrderBy(b => b.BookingDate)
            .ToListAsync();
        ViewBag.Schedule = schedule;

        // Võ sinh xếp lớp cố định của lớp HLV phụ trách (kèm số buổi QR đã điểm danh trong lớp).
        var thisMonth = TimeHelper.NowVN();
        ViewBag.Enrollments = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .Where(e => e.ClassId == id && e.Status == "Active")
            .OrderBy(e => e.Member!.FullName)
            .ToListAsync();
        ViewBag.AttendanceByMember = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.ClassId == id)
            .GroupBy(a => a.MemberId)
            .ToDictionaryAsync(g => g.Key, g => g.Count());
        ViewBag.AttendanceThisMonth = await _db.AttendanceRecords.AsNoTracking()
            .CountAsync(a => a.ClassId == id && a.CheckInTime.Year == thisMonth.Year && a.CheckInTime.Month == thisMonth.Month);

        return View(bookings);
    }
}
