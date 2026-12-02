using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin")]
[Route("admin/members")]
public class AdminMembersController : Controller
{
    private readonly AppDbContext _db;
    private readonly CloudinaryService _cloudinary;
    private readonly UserManager<IdentityUser> _userManager;

    public AdminMembersController(AppDbContext db, CloudinaryService cloudinary, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _cloudinary = cloudinary;
        _userManager = userManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? category)
    {
        var query = _db.Members.AsQueryable();
        if (!string.IsNullOrEmpty(category)) query = query.Where(m => m.Category == category);
        var members = await query.OrderBy(m => m.Id).ToListAsync();

        ViewBag.CategoryFilter = category;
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

            // KHÔNG đưa mật khẩu vào TempData (cookie có thể bị đọc).
            // Chỉ thông báo đã tạo tài khoản; mật khẩu ghi log server để admin xem.
            if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrEmpty(generatedPassword))
            {
                Console.WriteLine($"[INFO] Đã tạo tài khoản {email} với mật khẩu: {generatedPassword}");
                TempData["Success"] = $"Đã thêm thành viên và tạo tài khoản {email}. Mật khẩu đã ghi vào log server (xem console).";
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
            // Giữ AvatarUrl hiện tại để view preview không bị mất ảnh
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

            if (imageFile != null && imageFile.Length > 0)
            {
                await _cloudinary.DeleteAsync(existing.AvatarUrl);
                var newUrl = await _cloudinary.UploadAsync(imageFile, "clb-vo/members");
                if (!string.IsNullOrEmpty(newUrl))
                    existing.AvatarUrl = newUrl;
            }

            await _db.SaveChangesAsync();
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

    private async Task LoadEditViewBagAsync(int id)
    {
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

        await _cloudinary.DeleteAsync(member.AvatarUrl);

        var achievements = await _db.TournamentResults.Where(r => r.MemberId == id).ToListAsync();
        _db.TournamentResults.RemoveRange(achievements);

        _db.Members.Remove(member);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa thành viên và thành tích liên quan.";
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
    
    // Lấy danh sách các gói đã đăng ký của võ sinh này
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
    
    // Giả sử 1 tháng có 12 buổi, tạm tính tổng số buổi = months * 12
    // (Bạn có thể sửa lại công thức này tùy vào quy định CLB)
    int totalSessions = months * 12;

    var sub = new MemberSubscription
    {
        MemberId = memberId,
        PackageId = packageId,
        StartDate = startDate,
        EndDate = endDate,
        TotalSessions = totalSessions,
        RemainingSessions = totalSessions,
        PriceAtPurchase = package.PricePerMonth * months, // Tính tổng tiền
        Status = SubscriptionStatus.Active
    };

    _db.MemberSubscriptions.Add(sub);
    await _db.SaveChangesAsync();

    TempData["Success"] = $"Đã gia hạn gói '{package.Name}' ({months} tháng) cho {member.FullName}.";
    return RedirectToAction(nameof(AssignPackage), new { memberId = memberId });
}
}