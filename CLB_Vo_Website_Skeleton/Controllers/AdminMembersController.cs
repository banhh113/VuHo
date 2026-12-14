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
    private readonly INotificationService _notifications;

    public AdminMembersController(AppDbContext db, CloudinaryService cloudinary, UserManager<IdentityUser> userManager, IAuditService auditService, INotificationService notifications)
    {
        _db = db;
        _cloudinary = cloudinary;
        _userManager = userManager;
        _auditService = auditService;
        _notifications = notifications;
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
                    string roleName = (member.Category == "HLV" || member.Category == "Trợ giảng") ? "Coach" : "Member";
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

        // AUD-03: số buổi thật từ gói (cột số, hoặc parse chuỗi hiển thị rõ ràng).
        // Chưa chuẩn hoá được thì chặn — không tự đặt 12 buổi/tháng.
        var sessionsPerWeek = SubscriptionActivationService.ResolveSessionsPerWeekCount(package);
        if (sessionsPerWeek == null)
        {
            TempData["Error"] = $"Gói “{package.Name}” chưa có số buổi/tuần dạng số rõ ràng. " +
                "Admin bổ sung ô “Số buổi/tuần (số)” ở trang quản lý gói rồi cấp lại.";
            return RedirectToAction(nameof(AssignPackage), new { memberId });
        }

        // AUD-07: cảnh báo/chặn chồng gói Active còn hiệu lực để Admin xác nhận gia hạn nối tiếp.
        // Đọc gói chồng lấn TRONG transaction Serializable để hai lần cấp song song
        // không cùng đọc trạng thái cũ rồi tạo hai gói nối tiếp chồng nhau.
        var today = TimeHelper.NowVN().Date;
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted);
        var overlapping = await _db.MemberSubscriptions.AsNoTracking()
            .Where(s => s.MemberId == memberId && s.Status == SubscriptionStatus.Active && s.EndDate >= today)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);
        var startDate = overlapping != null ? overlapping.EndDate.AddDays(1) : today;
        var endDate = startDate.AddMonths(months).AddDays(-1);
        var totalSessions = SubscriptionActivationService.ComputeTotalSessions(sessionsPerWeek.Value, months);
        var sub = new MemberSubscription
        {
            MemberId = memberId,
            PackageId = packageId,
            StartDate = startDate,
            EndDate = endDate,
            TotalSessions = totalSessions,
            RemainingSessions = totalSessions,
            PriceAtPurchase = package.PricePerMonth * months,
            PackageNameAtPurchase = package.Name,
            BenefitsAtPurchase = package.Benefits,
            Status = SubscriptionStatus.Active
        };

        _db.MemberSubscriptions.Add(sub);
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("assign-package", "MemberSubscription", sub.Id.ToString(),
            $"member={memberId}; package={packageId}; months={months}; sessions={totalSessions}; {(overlapping != null ? "renew-after:" + overlapping.Id : "new")}");

        // AUD-15: thông báo cho võ sinh (best-effort, không làm hỏng cấp gói).
        if (!string.IsNullOrWhiteSpace(member.UserId))
        {
            try
            {
                await _notifications.NotifyUserAsync(member.UserId,
                    "Gói tập đã được cấp/gia hạn",
                    $"CLB {(overlapping != null ? "đã gia hạn gói" : "đã cấp gói")} “{package.Name}” cho bạn: {totalSessions} buổi, từ {startDate:dd/MM/yyyy} đến {endDate:dd/MM/yyyy}.",
                    "/portal", HttpContext.RequestAborted);
            }
            catch { /* thông báo lỗi không được làm hỏng nghiệp vụ gói */ }
        }

        TempData["Success"] = overlapping != null
            ? $"Đã gia hạn gói '{package.Name}' ({months} tháng, {totalSessions} buổi) cho {member.FullName} — nối tiếp từ {startDate:dd/MM/yyyy} (gói cũ còn đến {overlapping.EndDate:dd/MM/yyyy})."
            : $"Đã cấp gói '{package.Name}' ({months} tháng, {totalSessions} buổi, đến {endDate:dd/MM/yyyy}) cho {member.FullName}.";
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

    [HttpGet("transfer-requests")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> TransferRequests()
    {
        var requests = await _db.SubscriptionTransferRequests
            .AsNoTracking()
            .Include(request => request.Subscription)
                .ThenInclude(subscription => subscription!.Package)
            .Include(request => request.FromMember)
            .Include(request => request.ToMember)
            .OrderByDescending(request => request.CreatedAt)
            .ToListAsync(HttpContext.RequestAborted);
        return View(requests);
    }

    [HttpPost("approve-transfer/{id:long}")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveTransfer(long id, string? adminNote)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var request = await _db.SubscriptionTransferRequests
            .Include(item => item.Subscription)
            .Include(item => item.FromMember)
            .Include(item => item.ToMember)
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (request == null) return NotFound();
        if (request.Status != SubscriptionTransferStatus.Pending
            || request.Subscription == null
            || request.FromMember == null
            || request.ToMember == null
            || request.Subscription.MemberId != request.FromMemberId
            || request.Subscription.Status != SubscriptionStatus.Active
            || request.Subscription.EndDate < TimeHelper.NowVN().Date
            || request.Subscription.RemainingSessions <= 0)
        {
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            TempData["Error"] = "Yêu cầu hoặc gói tập đã thay đổi, không còn đủ điều kiện chuyển nhượng.";
            return RedirectToAction(nameof(TransferRequests));
        }

        var hasPendingPause = await _db.PauseRequests.AnyAsync(item =>
            item.MemberSubscriptionId == request.SubscriptionId && item.Status == PauseStatus.Pending,
            HttpContext.RequestAborted);
        var recipient = request.ToMember.UserId == null
            ? null
            : await _userManager.FindByIdAsync(request.ToMember.UserId);
        if (hasPendingPause || recipient == null || !await _userManager.IsInRoleAsync(recipient, "Member"))
        {
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            TempData["Error"] = "Gói đang có yêu cầu bảo lưu hoặc người nhận không còn là võ sinh hợp lệ.";
            return RedirectToAction(nameof(TransferRequests));
        }

        request.Subscription.MemberId = request.ToMemberId!.Value;
        request.Status = SubscriptionTransferStatus.Approved;
        request.ReviewedByUserId = _userManager.GetUserId(User);
        request.ReviewedByName = User.Identity?.Name;
        request.ReviewedAt = TimeHelper.NowVN();
        request.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? null : adminNote.Trim();

        var noticeText = $"Gói {request.Subscription.Package?.Name ?? "tập"} đã được chuyển từ {request.FromMemberName} sang bạn.";
        if (!string.IsNullOrWhiteSpace(request.FromMember.UserId))
        {
            _db.Notifications.Add(new Notification
            {
                UserId = request.FromMember.UserId,
                Title = "Đã duyệt chuyển nhượng gói tập",
                Body = noticeText,
                Url = "/portal"
            });
        }
        if (!string.IsNullOrWhiteSpace(request.ToMember.UserId))
        {
            _db.Notifications.Add(new Notification
            {
                UserId = request.ToMember.UserId,
                Title = "Bạn nhận được gói tập",
                Body = noticeText,
                Url = "/portal"
            });
        }

        try
        {
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            // AUD-09: gói đã đổi bởi thao tác song song (RowVersion) — tải lại trang.
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            TempData["Error"] = "Gói tập vừa được thay đổi bởi thao tác khác. Vui lòng tải lại trang và thử lại.";
            return RedirectToAction(nameof(TransferRequests));
        }
        await transaction.CommitAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("ApproveTransfer", "MemberSubscription", request.SubscriptionId.ToString(),
            $"Admin đã chuyển gói từ {request.FromMemberName} sang {request.ToMemberName}.");
        TempData["Success"] = $"Đã chuyển gói tập cho {request.ToMemberName}.";
        return RedirectToAction(nameof(TransferRequests));
    }

    [HttpPost("reject-transfer/{id:long}")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectTransfer(long id, string? adminNote)
    {
        if (adminNote?.Length > 1000)
        {
            TempData["Error"] = "Ghi chú xử lý không được vượt quá 1000 ký tự.";
            return RedirectToAction(nameof(TransferRequests));
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted);
        var request = await _db.SubscriptionTransferRequests
            .Include(item => item.FromMember)
            .Include(item => item.ToMember)
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (request == null) return NotFound();
        if (request.Status != SubscriptionTransferStatus.Pending)
        {
            TempData["Error"] = "Yêu cầu này đã được xử lý.";
            return RedirectToAction(nameof(TransferRequests));
        }

        request.Status = SubscriptionTransferStatus.Rejected;
        request.ReviewedByUserId = _userManager.GetUserId(User);
        request.ReviewedByName = User.Identity?.Name;
        request.ReviewedAt = TimeHelper.NowVN();
        request.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? "Yêu cầu chưa đủ điều kiện." : adminNote.Trim();
        foreach (var userId in new[] { request.FromMember?.UserId, request.ToMember?.UserId }
                     .Where(userId => !string.IsNullOrWhiteSpace(userId)).Distinct(StringComparer.Ordinal))
        {
            _db.Notifications.Add(new Notification
            {
                UserId = userId!,
                Title = "Yêu cầu chuyển nhượng chưa được duyệt",
                Body = request.AdminNote,
                Url = "/portal"
            });
        }
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("RejectTransfer", "MemberSubscription", request.SubscriptionId.ToString(),
            $"Admin từ chối chuyển gói cho {request.ToMemberName}.");
        TempData["Success"] = "Đã từ chối yêu cầu chuyển nhượng.";
        return RedirectToAction(nameof(TransferRequests));
    }

    [HttpPost("approve-pause/{id}")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApprovePause(int id)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted);
        var req = await _db.PauseRequests
            .Include(p => p.MemberSubscription)
            .Include(p => p.Member)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (req == null || req.Status != PauseStatus.Pending) { await transaction.RollbackAsync(); return NotFound(); }

        if (await _db.SubscriptionTransferRequests.AnyAsync(request =>
                request.SubscriptionId == req.MemberSubscriptionId
                && request.Status == SubscriptionTransferStatus.Pending))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Gói đang có yêu cầu chuyển nhượng chờ xử lý. Hãy xử lý yêu cầu đó trước.";
            return RedirectToAction(nameof(PauseRequests));
        }

        if (req.MemberSubscription == null
            || req.MemberSubscription.Status != SubscriptionStatus.Active
            || req.MemberSubscription.EndDate.Date < TimeHelper.NowVN().Date
            || req.StartDate.Date < TimeHelper.NowVN().Date
            || req.EndDate.Date > req.MemberSubscription.EndDate.Date
            || req.EndDate.Date < req.StartDate.Date)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Gói đã hết hạn hoặc yêu cầu không hợp lệ nên không thể duyệt bảo lưu.";
            return RedirectToAction(nameof(PauseRequests));
        }

        int daysToAdd = (req.EndDate - req.StartDate).Days + 1;

        if (req.MemberSubscription.EndDate.Date > DateTime.MaxValue.Date.AddDays(-daysToAdd))
        {
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            TempData["Error"] = "Ngày hết hạn sau khi bảo lưu vượt quá giới hạn lịch.";
            return RedirectToAction(nameof(PauseRequests));
        }

        if (req.MemberSubscription != null)
        {
            req.MemberSubscription.EndDate = req.MemberSubscription.EndDate.AddDays(daysToAdd);
            // Đợt 11/đợt 5 (Paused = đóng băng toàn bộ theo xác nhận chủ dự án):
            // duyệt bảo lưu chuyển gói sang Paused; NotificationBackgroundService sẽ
            // tự mở lại Active khi qua kỳ bảo lưu đã duyệt.
            req.MemberSubscription.Status = SubscriptionStatus.Paused;
        }

        req.Status = PauseStatus.Approved;
        req.AdminNote = $"Duyệt bởi {User.Identity?.Name} vào {TimeHelper.NowVN():dd/MM/yyyy}";
        req.ReviewedByUserId = _userManager.GetUserId(User);
        req.ReviewedByName = User.Identity?.Name;
        req.ReviewedAt = TimeHelper.NowVN();

        try
        {
            await _db.SaveChangesAsync();
            if (!string.IsNullOrWhiteSpace(req.Member?.UserId))
                _db.Notifications.Add(new Notification
                {
                    UserId = req.Member.UserId,
                    Title = "Yêu cầu bảo lưu đã được duyệt",
                    Body = $"Gói tập được cộng thêm {daysToAdd} ngày bảo lưu.",
                    Url = "/portal"
                });
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // AUD-09: gói đã đổi bởi thao tác song song (RowVersion) — tải lại trang.
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            TempData["Error"] = "Gói tập vừa được thay đổi bởi thao tác khác. Vui lòng tải lại trang và thử lại.";
            return RedirectToAction(nameof(PauseRequests));
        }
        await transaction.CommitAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("ApprovePause", "PauseRequest", req.Id.ToString(),
            $"Admin duyệt bảo lưu gói #{req.MemberSubscriptionId}, cộng {daysToAdd} ngày.");
        TempData["Success"] = $"Đã duyệt. Đã cộng thêm {daysToAdd} ngày vào gói tập của {req.Member?.FullName}.";
        return RedirectToAction(nameof(PauseRequests));
    }

    [HttpPost("reject-pause/{id}")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectPause(int id, string? adminNote)
    {
        if (adminNote?.Length > 1000)
        {
            TempData["Error"] = "Ghi chú xử lý không được vượt quá 1000 ký tự.";
            return RedirectToAction(nameof(PauseRequests));
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted);
        var req = await _db.PauseRequests.Include(p => p.Member).FirstOrDefaultAsync(p => p.Id == id);
        if (req == null || req.Status != PauseStatus.Pending) return NotFound();

        req.Status = PauseStatus.Rejected;
        req.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? "Yêu cầu chưa đủ điều kiện." : adminNote.Trim();
        req.ReviewedByUserId = _userManager.GetUserId(User);
        req.ReviewedByName = User.Identity?.Name;
        req.ReviewedAt = TimeHelper.NowVN();

        if (!string.IsNullOrWhiteSpace(req.Member?.UserId))
            _db.Notifications.Add(new Notification
            {
                UserId = req.Member.UserId,
                Title = "Yêu cầu bảo lưu chưa được duyệt",
                Body = req.AdminNote,
                Url = "/portal"
            });
        await _db.SaveChangesAsync();
        await transaction.CommitAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("RejectPause", "PauseRequest", req.Id.ToString(), "Admin từ chối yêu cầu bảo lưu.");
        TempData["Success"] = "Đã từ chối yêu cầu.";
        return RedirectToAction(nameof(PauseRequests));
    }

    private static string? CleanPhone(string? phone)
    {
        var clean = phone?.Replace(" ", "").Trim();
        return string.IsNullOrEmpty(clean) ? null : clean;
    }
}
