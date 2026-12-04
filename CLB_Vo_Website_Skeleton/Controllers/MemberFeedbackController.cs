using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("member-feedback")]
[Route("portal/feedback")]
public class MemberFeedbackController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public MemberFeedbackController(AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user!.Id);
        if (member == null) return NotFound();

        var notes = await _db.ProgressNotes
            .Where(p => p.MemberId == member.Id)
            .OrderByDescending(p => p.Date)
            .ToListAsync();

        var feedbacks = await _db.Feedbacks
            .Where(f => f.MemberId == member.Id)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync();

        ViewBag.Member = member;
        ViewBag.Feedbacks = feedbacks;

        return View(notes);
    }

    [HttpPost("send")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int rating, string? comment, string? coachName)
    {
        var user = await _userManager.GetUserAsync(User);
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user!.Id);
        if (member == null) return NotFound();

        if (rating < 1 || rating > 5)
        {
            TempData["Error"] = "Điểm đánh giá phải từ 1 đến 5 sao.";
            return RedirectToAction(nameof(Index));
        }

        _db.Feedbacks.Add(new Feedback
        {
            MemberId = member.Id,
            Rating = rating,
            Comment = comment,
            CoachName = coachName
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Cảm ơn bạn đã gửi đánh giá!";
        return RedirectToAction(nameof(Index));
    }
}