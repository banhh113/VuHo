using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Models;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("member-feedback")]
[TypeFilter(typeof(RequireCurrentPoliciesFilter))]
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
        if (user == null) return Challenge();
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (member == null) return NotFound();

        await PopulatePageAsync(member);
        return View(new MemberFeedbackInputModel());
    }

    [HttpPost("send")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send([Bind(Prefix = "")] MemberFeedbackInputModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user.Id);
        if (member == null) return NotFound();

        if (!ModelState.IsValid)
        {
            await PopulatePageAsync(member);
            return View("Index", model);
        }

        _db.Feedbacks.Add(new Feedback
        {
            MemberId = member.Id,
            Rating = model.Rating,
            Comment = string.IsNullOrWhiteSpace(model.Comment) ? null : model.Comment.Trim(),
            CoachName = string.IsNullOrWhiteSpace(model.CoachName) ? null : model.CoachName.Trim()
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Cảm ơn bạn đã gửi đánh giá!";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulatePageAsync(Member member)
    {
        var notes = await _db.ProgressNotes
            .Where(p => p.MemberId == member.Id)
            .OrderByDescending(p => p.Date)
            .ToListAsync();

        var feedbacks = await _db.Feedbacks
            .Where(f => f.MemberId == member.Id)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync();

        ViewBag.ProgressNotes = notes;
        ViewBag.Member = member;
        ViewBag.Feedbacks = feedbacks;
    }
}