using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CLBVo.ViewModels;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("feedback-management")]
[Route("admin/feedback")]
public class AdminFeedbackController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public AdminFeedbackController(AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // 1. Danh sách đánh giá
    [HttpGet("")]
    public async Task<IActionResult> Index(int? rating, bool? unread)
    {
        var query = _db.Feedbacks.IgnoreQueryFilters().Include(f => f.Member).AsQueryable();

        if (rating.HasValue)
            query = query.Where(f => f.Rating == rating.Value);

        if (unread == true)
            query = query.Where(f => f.Reply == null);

        var list = await query.OrderByDescending(f => f.CreatedAt).ToListAsync();
        
        ViewBag.RatingFilter = rating;
        ViewBag.UnreadFilter = unread;
        ViewBag.TotalReviews = await _db.Feedbacks.CountAsync();
        ViewBag.AverageRating = await _db.Feedbacks.AnyAsync() 
            ? await _db.Feedbacks.AverageAsync(f => (double)f.Rating) 
            : 0;
        ViewBag.UnrepliedCount = await _db.Feedbacks.CountAsync(f => f.Reply == null);

        return View(list);
    }

    // 2. Phản hồi đánh giá
    [HttpPost("reply/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, [Bind(Prefix = "")] FeedbackReplyInputModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        var fb = await _db.Feedbacks.FindAsync(id);
        if (fb == null) return NotFound();

        if (!ModelState.IsValid)
        {
            var feedbacks = await _db.Feedbacks.IgnoreQueryFilters().Include(feedback => feedback.Member)
                .OrderByDescending(feedback => feedback.CreatedAt)
                .ToListAsync();
            await PopulateIndexViewDataAsync();
            return View("Index", feedbacks);
        }

        fb.Reply = model.Reply.Trim();
        fb.RepliedBy = user?.Email?.Split('@')[0] ?? "Admin";
        fb.RepliedAt = TimeHelper.NowVN();

        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã gửi phản hồi.";
        return RedirectToAction(nameof(Index));
    }

    // 3. Trang ghi nhận xét tiến bộ (chọn võ sinh)
    [HttpGet("progress")]
    public async Task<IActionResult> Progress()
    {
        var members = await _db.Members
            .Where(m => m.Category != "HLV" && m.Category != "Trợ giảng") // Chỉ lấy võ sinh
            .OrderBy(m => m.FullName)
            .ToListAsync();
        return View(members);
    }

    // 4. Trang ghi nhận xét cho 1 võ sinh cụ thể
    [HttpGet("progress/{memberId}")]
    public async Task<IActionResult> ProgressDetail(int memberId)
    {
        var member = await _db.Members.FindAsync(memberId);
        if (member == null) return NotFound();

        var notes = await _db.ProgressNotes
            .Where(p => p.MemberId == memberId)
            .OrderByDescending(p => p.Date)
            .ToListAsync();

        ViewBag.Member = member;
        return View(notes);
    }

    // 5. Lưu nhận xét tiến bộ
    [HttpPost("progress/{memberId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddProgress(int memberId, [Bind(Prefix = "")] ProgressNoteInputModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        var member = await _db.Members.FindAsync(memberId);
        if (member == null) return NotFound();

        if (!ModelState.IsValid)
        {
            ViewBag.Member = member;
            var existingNotes = await _db.ProgressNotes
                .Where(progress => progress.MemberId == memberId)
                .OrderByDescending(progress => progress.Date)
                .ToListAsync();
            return View("ProgressDetail", existingNotes);
        }

        _db.ProgressNotes.Add(new ProgressNote
        {
            MemberId = memberId,
            CoachId = user?.Id ?? "",
            CoachName = user?.Email?.Split('@')[0] ?? "HLV",
            Note = model.Note.Trim(),
            Date = TimeHelper.NowVN()
        });

        // Nếu HLV có cập nhật trình độ mới
        if (!string.IsNullOrEmpty(model.NewLevel) && model.NewLevel != member.Level)
        {
            member.Level = model.NewLevel;
            TempData["Success"] = "Đã lưu nhận xét và cập nhật trình độ mới!";
        }
        else
        {
            TempData["Success"] = "Đã lưu nhận xét.";
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(ProgressDetail), new { memberId });
    }

    private async Task PopulateIndexViewDataAsync()
    {
        ViewBag.RatingFilter = null;
        ViewBag.UnreadFilter = null;
        ViewBag.TotalReviews = await _db.Feedbacks.CountAsync();
        ViewBag.AverageRating = await _db.Feedbacks.AnyAsync()
            ? await _db.Feedbacks.AverageAsync(feedback => (double)feedback.Rating)
            : 0;
        ViewBag.UnrepliedCount = await _db.Feedbacks.CountAsync(feedback => feedback.Reply == null);
    }
}
