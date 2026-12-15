using CLBVo.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CLBVo.Services;

namespace CLBVo.Controllers;

[Authorize]
[Route("notifications")]
public class NotificationController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public NotificationController(AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        // HLV thuần (role Coach, không phải Admin) không xem thông báo khu quản trị:
        // lọc tại server như /coach/notifications — chỉ còn thông báo dành cho HLV.
        var isPureCoach = User.IsInRole("Coach") && !User.IsInRole("Admin");

        await _db.Notifications
            .Where(notification => notification.UserId == user.Id && !notification.IsRead
                && (!isPureCoach || notification.Url == null || !notification.Url.StartsWith("/admin/")))
            .ExecuteUpdateAsync(updates => updates.SetProperty(notification => notification.IsRead, true));

        var notifs = await _db.Notifications
            .Where(n => n.UserId == user.Id
                && (!isPureCoach || n.Url == null || !n.Url.StartsWith("/admin/")))
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();

        return View(notifs);
    }

    [HttpPost("mark-read/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var notif = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == user.Id);
        
        if (notif != null)
        {
            notif.IsRead = true;
            await _db.SaveChangesAsync();
        }
        return Json(new { success = true });
    }

    [HttpGet("admin-unread-counts")]
    public async Task<IActionResult> GetAdminUnreadCounts()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        // Endpoint này chỉ _AdminLayout gọi; vẫn lọc /admin/* cho HLV thuần
        // để gọi trực tiếp cũng không lộ số thông báo khu quản trị.
        var isPureCoach = User.IsInRole("Coach") && !User.IsInRole("Admin");
        var unread = _db.Notifications
            .AsNoTracking()
            .Where(notification => notification.UserId == user.Id && !notification.IsRead
                && (!isPureCoach || notification.Url == null || !notification.Url.StartsWith("/admin/")));

        var total = await unread.CountAsync();
        var payments = await unread.CountAsync(notification => notification.Url == AdminNotificationUrls.Payments);
        var registrations = await unread.CountAsync(notification => notification.Url == AdminNotificationUrls.Registrations);
        var supportInbox = await unread.CountAsync(notification => notification.Url == AdminNotificationUrls.SupportInbox);

        return Json(new { total, payments, registrations, supportInbox });
    }

    // API lấy số lượng chưa đọc để hiển thị lên icon chuông
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Json(0);

        var isPureCoach = User.IsInRole("Coach") && !User.IsInRole("Admin");
        var count = await _db.Notifications.CountAsync(n => n.UserId == user.Id && !n.IsRead
            && (!isPureCoach || n.Url == null || !n.Url.StartsWith("/admin/")));
        return Json(count);
    }
}