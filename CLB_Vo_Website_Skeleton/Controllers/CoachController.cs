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
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        // Lấy thông tin HLV từ bảng Member dựa vào UserId
        var coach = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (coach == null)
        {
            TempData["Error"] = "Không tìm thấy hồ sơ giảng dạy của bạn.";
            return RedirectToAction("Index", "Home");
        }

        // Lấy lịch dạy của HLV này (Dựa vào tên HLV được lưu trong bảng ClassSchedule)
        // Nếu bạn có cột CoachId trong ClassSchedule thì sẽ query theo ID sẽ chuẩn hơn.
        var schedules = await _db.ClassSchedules
            .Where(c => c.CoachName == coach.FullName && c.IsActive)
            .OrderBy(c => c.DayOfWeek)
            .ThenBy(c => c.StartTime)
            .ToListAsync();

        ViewBag.Coach = coach;

        // Đếm tổng số buổi đã dạy (tạm tính dựa trên số lượt điểm danh)
        ViewBag.TotalStudents = await _db.Members.CountAsync(m => m.Category == "Boxing" || m.Category == "Kickboxing");

        return View(schedules);
    }

    [HttpGet("class-detail/{id}")]
    public async Task<IActionResult> ClassDetail(int id, DateTime? date)
    {
        var schedule = await _db.ClassSchedules.FindAsync(id);
        if (schedule == null) return NotFound();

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
        return View(bookings);
    }
}