using CLBVo.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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

        var notifs = await _db.Notifications
            .Where(n => n.UserId == user.Id)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();

        return View(notifs);
    }

    [HttpPost("mark-read/{id}")]
    public async Task<IActionResult> MarkRead(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        var notif = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == user!.Id);
        
        if (notif != null)
        {
            notif.IsRead = true;
            await _db.SaveChangesAsync();
        }
        return Json(new { success = true });
    }

    // API lấy số lượng chưa đọc để hiển thị lên icon chuông
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Json(0);

        var count = await _db.Notifications.CountAsync(n => n.UserId == user.Id && !n.IsRead);
        return Json(count);
    }
}