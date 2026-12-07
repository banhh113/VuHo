using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("training-management")]
[Route("admin/members")]
public class AdminMembersController : Controller
{
    private readonly AppDbContext _db;
    private readonly CloudinaryService _cloudinary;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IAuditService _auditService;

    public AdminMembersController(AppDbContext db, CloudinaryService cloudinary, UserManager<IdentityUser> userManager, IAuditService auditService)
    {
        _db = db;
        _cloudinary = cloudinary;
        _userManager = userManager;
        _auditService = auditService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? category, string? keyword, int page = 1)
    {
        var query = _db.Members.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(category)) query = query.Where(m => m.Category == category);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(m => m.FullName.Contains(keyword)
                || m.Role.Contains(keyword)
                || (m.Category != null && m.Category.Contains(keyword)));
        var members = await PagedList<Member>.CreateAsync(query.OrderBy(m => m.Id), page, 10, HttpContext.RequestAborted);

        ViewBag.CategoryFilter = category;
        ViewBag.Keyword = keyword;
        ViewBag.Page = members.Page;
        ViewBag.TotalPages = members.TotalPages;
        ViewBag.TotalCount = members.TotalCount;
        ViewBag.CountAll = await _db.Members.CountAsync();
        ViewBag.CountBoxing = await _db.Members.CountAsync(m => m.Category == "Boxing");
        ViewBag.CountKickboxing = await _db.Members.CountAsync(m => m.Category == "Kickboxing");
        ViewBag.CountAssistant = await _db.Members.CountAsync(m => m.Category == "Trợ giảng");
        ViewBag.CountHLV = await _db.Members.CountAsync(m => m.Category == "HLV");
        return View(members);
    }

    [HttpGet("create")]
    public IActionResult Create() => View(new Member());

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Member member, IFormFile? imageFile, string? email)
    {
        if (!ModelState.IsValid) return View(member);

        string? uploadedUrl = null;
        IdentityUser? newUser = null;
        string? generatedPassword = null;
        bool userCreated = false;

        try
        {
            member.FullName = member.FullName ?? "";
            member.Role = member.Role ?? "";
            member.Description = member.Description ?? "";
            member.Category = string.IsNullOrEmpty(member.Category) ? "Boxing" : member.Category;
            member.Phone = CleanPhone(member.Phone);
            member.DateOfBirth = member.DateOfBirth?.Date;
            member.JoinDate = member.JoinDate?.Date ?? TimeHelper.NowVN().Date;
            member.Address = member.Address?.Trim();
            member.GuardianName = member.GuardianName?.Trim();
            member.GuardianPhone = CleanPhone(member.GuardianPhone);
            member.EmergencyContactName = member.EmergencyContactName?.Trim();
            member.EmergencyContactPhone = CleanPhone(member.EmergencyContactPhone);
            member.HealthNote = string.IsNullOrWhiteSpace(member.HealthNote) ? null : member.HealthNote.Trim();

            uploadedUrl = await _cloudinary.UploadAsync(imageFile, "clb-vo/members");
            member.AvatarUrl = uploadedUrl;

            if (!string.IsNullOrWhiteSpace(email))
            {
                newUser = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
                generatedPassword = PasswordHelper.GenerateRandomPassword();

                var result = await _userManager.CreateAsync(newUser, generatedPassword);
                if (result.Succeeded)
                {
                    userCreated = true;
                    string roleName = (member.Category == "HLV" || member.Category == "Trợ giảng") ? "HLV" : "Member";
                    await _userManager.AddToRoleAsync(newUser, roleName);

                    member.UserId = newUser.Id;
                }
                else
                {
                    throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }

            _db.Members.Add(member);
            await _db.SaveChangesAsync();
            await _auditService.LogAsync("Create", "Member", member.Id.ToString(), "Tạo hội viên.");

            if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrEmpty(generatedPassword))
            {
                TempData["Success"] = $"Đã thêm thành viên và tạo tài khoản {email}. Mật khẩu: {generatedPassword}";
            }
            else
            {
                TempData["Success"] = "Đã thêm thành viên (Không tạo tài khoản do không nhập Email).";
            }

            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            if (!string.IsNullOrEmpty(uploadedUrl))
            {
                await _cloudinary.DeleteAsync(uploadedUrl);
            }
            if (userCreated && newUser != null)
            {
                await _userManager.DeleteAsync(newUser);
            }

            if (ex is InvalidOperationException)
            {
                ModelState.AddModelError("", ex.Message);
            }
            else
            {
                ModelState.AddModelError("", "Không thể thêm thành viên. Vui lòng thử lại.");
            }

            return View(member);
        }
    }

    [HttpGet("edit/{id}")]
    public async Task<IActionResult> Edit(int id)
    {
        var member = await _db.Members.FindAsync(id);
        if (member == null) return NotFound();

        await LoadEditViewBagAsync(id);
        return View(member);
    }

    [HttpPost("edit/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Member member, IFormFile? imageFile)
    {
        if (id != member.Id) return NotFound();

        var existing = await _db.Members.FindAsync(id);
        if (existing == null) return NotFound();

        if (!ModelState.IsValid)
        {
            member.AvatarUrl = existing.AvatarUrl;
            await LoadEditViewBagAsync(id);
            return View(member);
        }

        try
        {
            existing.FullName = member.FullName ?? "";
            existing.Role = member.Role ?? "";
            existing.Description = member.Description ?? "";
            existing.Category = string.IsNullOrEmpty(member.Category) ? "Boxing" : member.Category;
            existing.Phone = CleanPhone(member.Phone);
            existing.DateOfBirth = member.DateOfBirth?.Date;
            existing.JoinDate = member.JoinDate?.Date;
            existing.Gender = member.Gender;
            existing.Address = member.Address;
            existing.GuardianName = member.GuardianName;
            existing.GuardianPhone = CleanPhone(member.GuardianPhone);
            existing.EmergencyContactName = member.EmergencyContactName;
            existing.EmergencyContactPhone = CleanPhone(member.EmergencyContactPhone);
            existing.HealthNote = member.HealthNote;

            if (imageFile != null && imageFile.Length > 0)
            {
                await _cloudinary.DeleteAsync(existing.AvatarUrl);
                var newUrl = await _cloudinary.UploadAsync(imageFile, "clb-vo/members");
                if (!string.IsNullOrEmpty(newUrl))
                    existing.AvatarUrl = newUrl;
            }

            await _db.SaveChangesAsync();
            await _auditService.LogAsync("Update", "Member", existing.Id.ToString(), "Cập nhật thông tin hội viên.");
            TempData["Success"] = "Đã cập nhật thành viên.";
            return RedirectToAction(nameof(Edit), new { id });
        }
        catch (Exception)
        {
            ModelState.AddModelError("", "Có lỗi xảy ra khi cập nhật. Vui lòng thử lại.");
            member.AvatarUrl = existing.AvatarUrl;
            await LoadEditViewBagAsync(id);
            return View(member);
        }
    }

    [HttpPost("toggle-public/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePublic(int id)
    {
        var member = await _db.Members.FindAsync(id);
        if (member == null) return NotFound();

        member.IsPublic = !member.IsPublic;
        await _db.SaveChangesAsync();
        await _auditService.LogAsync(
            "TogglePublicVisibility",
            "Member",
            member.Id.ToString(),
            $"Đã {(member.IsPublic ? "bật" : "tắt")} hiển thị hồ sơ trên website.");

        TempData["Success"] = member.IsPublic
            ? "Đã bật hiển thị hồ sơ trên website."
            : "Đã tắt hiển thị hồ sơ trên website.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadEditViewBagAsync(int id)
    {
        ViewBag.Consents = await _db.ConsentRecords
            .AsNoTracking()
            .Where(consent => consent.MemberId == id)
            .OrderByDescending(consent => consent.AcceptedAt)
            .ThenByDescending(consent => consent.Id)
            .ToListAsync();

        ViewBag.Achievements = await _db.TournamentResults
            .Include(r => r.Tournament)
            .Where(r => r.MemberId == id)
            .OrderByDescending(r => r.Tournament!.Year)
            .ThenByDescending(r => r.Id)
            .ToListAsync();

        ViewBag.Tournaments = await _db.Tournaments
            .OrderByDescending(t => t.Year)
            .ThenBy(t => t.Name)
            .ToListAsync();
    }

    [HttpPost("add-achievement/{memberId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAchievement(int memberId, int? tournamentId, string? tournamentNameText, string medal, string? category, string? note)
    {
        var member = await _db.Members.FindAsync(memberId);
        if (member == null) return NotFound();

        if (string.IsNullOrWhiteSpace(medal))
        {
            TempData["Error"] = "Vui lòng chọn huy chương.";
            return RedirectToAction(nameof(Edit), new { id = memberId });
        }

        if (!tournamentId.HasValue && string.IsNullOrWhiteSpace(tournamentNameText))
        {
            TempData["Error"] = "Vui lòng chọn giải đấu hoặc nhập tên giải.";
            return RedirectToAction(nameof(Edit), new { id = memberId });
        }

        var result = new TournamentResult
        {
            MemberId = memberId,
            MemberName = member.FullName,
            TournamentId = tournamentId,
            TournamentNameText = string.IsNullOrWhiteSpace(tournamentNameText) ? null : tournamentNameText.Trim(),
            Medal = medal ?? "",
            Category = category ?? "",
            Note = note ?? ""
        };

        if (tournamentId.HasValue) result.TournamentNameText = null;

        _db.TournamentResults.Add(result);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã thêm thành tích.";
        return RedirectToAction(nameof(Edit), new { id = memberId });
    }

    [HttpPost("delete-achievement/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAchievement(int id)
    {
        var result = await _db.TournamentResults.FindAsync(id);
        if (result == null) return NotFound();

        var memberId = result.MemberId ?? 0;
        _db.TournamentResults.Remove(result);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa thành tích.";
        return RedirectToAction(nameof(Edit), new { id = memberId });
    }

    [HttpPost("delete/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var member = await _db.Members.FindAsync(id);
        if (member == null) return NotFound();

        member.IsDeleted = true;
        member.DeletedAt = TimeHelper.NowVN();
        await _db.SaveChangesAsync();
        await _auditService.LogAsync("SoftDelete", "Member", member.Id.ToString(), "Đưa hội viên vào thùng rác.");
        TempData["Success"] = "Đã chuyển thành viên vào thùng rác. Lịch sử được giữ nguyên.";
        return RedirectToAction(nameof(Index));
    }

    // ==================== QUẢN LÝ GÓI TẬP CỦA VÕ SINH ====================

    [HttpGet("assign-package/{memberId}")]
    public async Task<IActionResult> AssignPackage(int memberId)
    {
        var member = await _db.Members.FindAsync(memberId);
        if (member == null) return NotFound();

        ViewBag.Member = member;
        ViewBag.Packages = await _db.TrainingPackages.Where(p => p.IsActive).ToListAsync();

        ViewBag.Subscriptions = await _db.MemberSubscriptions
            .Include(s => s.Package)
            .Where(s => s.MemberId == memberId)
            .OrderByDescending(s => s.StartDate)
            .ToListAsync();

        return View();
    }

    [HttpPost("assign-package/{memberId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignPackage(int memberId, int packageId, int months)
    {
        var member = await _db.Members.FindAsync(memberId);
        var package = await _db.TrainingPackages.FindAsync(packageId);

        if (member == null || package == null) return NotFound();
        if (months <= 0) months = 1;

        var startDate = TimeHelper.NowVN().Date;
        var endDate = startDate.AddMonths(months);

        int totalSessions = months * 12;

        var sub = new MemberSubscription
        {
            MemberId = memberId,
            PackageId = packageId,
            StartDate = startDate,
            EndDate = endDate,
            TotalSessions = totalSessions,
            RemainingSessions = totalSessions,
            PriceAtPurchase = package.PricePerMonth * months,
            Status = SubscriptionStatus.Active
        };

        _db.MemberSubscriptions.Add(sub);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Đã gia hạn gói '{package.Name}' ({months} tháng) cho {member.FullName}.";
        return RedirectToAction(nameof(AssignPackage), new { memberId = memberId });
    }

    // ==================== QUẢN LÝ BẢO LƯU GÓI TẬP ====================

    [HttpGet("pause-requests")]
    public async Task<IActionResult> PauseRequests()
    {
        var requests = await _db.PauseRequests
            .IgnoreQueryFilters()
            .Include(p => p.Member)
            .Include(p => p.MemberSubscription)
            .ThenInclude(s => s!.Package)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return View(requests);
    }

    [HttpPost("approve-pause/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApprovePause(int id)
    {
        var req = await _db.PauseRequests
            .Include(p => p.MemberSubscription)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (req == null || req.Status != PauseStatus.Pending) return NotFound();

        int daysToAdd = (req.EndDate - req.StartDate).Days + 1;

        if (req.MemberSubscription != null)
        {
            req.MemberSubscription.EndDate = req.MemberSubscription.EndDate.AddDays(daysToAdd);
            if (req.MemberSubscription.Status == SubscriptionStatus.Expired)
            {
                req.MemberSubscription.Status = SubscriptionStatus.Active;
            }
        }

        req.Status = PauseStatus.Approved;
        req.AdminNote = $"Duyệt bởi {User.Identity?.Name} vào {TimeHelper.NowVN():dd/MM/yyyy}";

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Đã duyệt. Đã cộng thêm {daysToAdd} ngày vào gói tập của {req.Member?.FullName}.";
        return RedirectToAction(nameof(PauseRequests));
    }

    [HttpPost("reject-pause/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectPause(int id, string? adminNote)
    {
        var req = await _db.PauseRequests.FirstOrDefaultAsync(p => p.Id == id);
        if (req == null || req.Status != PauseStatus.Pending) return NotFound();

        req.Status = PauseStatus.Rejected;
        req.AdminNote = adminNote ?? $"Từ chối bởi {User.Identity?.Name}";

        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã từ chối yêu cầu.";
        return RedirectToAction(nameof(PauseRequests));
    }

    private static string? CleanPhone(string? phone)
    {
        var clean = phone?.Replace(" ", "").Trim();
        return string.IsNullOrEmpty(clean) ? null : clean;
    }
}