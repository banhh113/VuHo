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
[RequireRolePermission("member-portal")]
[Route("portal")]
public class MemberPortalController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public MemberPortalController(AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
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

    [HttpGet("my-qr")]
    public async Task<IActionResult> MyQr()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (member == null) return NotFound();

        return View(member);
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
        return View();
    }

    [HttpPost("pause-request")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestPause(int subscriptionId, DateTime startDate, DateTime endDate, string reason)
    {
        var user = await _userManager.GetUserAsync(User);
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user!.Id);
        if (member == null) return NotFound();

        if (startDate.Date < TimeHelper.NowVN().Date)
        {
            TempData["Error"] = "Ngày bắt đầu bảo lưu không được ở quá khứ.";
            return RedirectToAction(nameof(RequestPause));
        }

        if (endDate.Date < startDate.Date)
        {
            TempData["Error"] = "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.";
            return RedirectToAction(nameof(RequestPause));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "Vui lòng nhập lý do bảo lưu.";
            return RedirectToAction(nameof(RequestPause));
        }

        var sub = await _db.MemberSubscriptions.FindAsync(subscriptionId);
        if (sub == null || sub.MemberId != member.Id) return NotFound();

        _db.PauseRequests.Add(new PauseRequest
        {
            MemberId = member.Id,
            MemberSubscriptionId = subscriptionId,
            StartDate = startDate,
            EndDate = endDate,
            Reason = reason
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Đã gửi yêu cầu bảo lưu. Vui lòng chờ Admin duyệt.";
        return RedirectToAction(nameof(Index));
    }
}