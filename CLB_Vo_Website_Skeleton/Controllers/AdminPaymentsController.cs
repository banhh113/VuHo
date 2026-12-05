using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("payment-management")]
[Route("admin/payments")]
public class AdminPaymentsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IEmailService _emailService;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;

    public AdminPaymentsController(
        AppDbContext db,
        IEmailService emailService,
        IAuditService auditService,
        INotificationService notificationService)
    {
        _db = db;
        _emailService = emailService;
        _auditService = auditService;
        _notificationService = notificationService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(PackagePaymentStatus? status, string? keyword, int page = 1)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(userId))
            await _notificationService.MarkUrlAsReadAsync(userId, AdminNotificationUrls.Payments, HttpContext.RequestAborted);

        var query = _db.PackagePayments
            .AsNoTracking()
            .Include(payment => payment.Member)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(payment => payment.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var search = keyword.Trim();
            query = query.Where(payment =>
                payment.ReferenceCode.Contains(search)
                || payment.MemberName.Contains(search)
                || payment.PackageName.Contains(search));
        }

        ViewBag.StatusFilter = status?.ToString();
        ViewBag.Keyword = keyword;
        var payments = await PagedList<PackagePayment>.CreateAsync(
            query.OrderByDescending(payment => payment.CreatedAt), page, 10, HttpContext.RequestAborted);
        ViewBag.Page = payments.Page;
        ViewBag.TotalPages = payments.TotalPages;
        ViewBag.TotalCount = payments.TotalCount;
        return View(payments);
    }

    [HttpPost("confirm/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(int id)
    {
        var payment = await _db.PackagePayments
            .Include(item => item.Member)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (payment == null) return NotFound();
        if (payment.Status != PackagePaymentStatus.AwaitingReview)
        {
            TempData["Error"] = "Chỉ có thể xác nhận giao dịch đang chờ admin duyệt.";
            return RedirectToAction(nameof(Index));
        }

        payment.Status = PackagePaymentStatus.Confirmed;
        payment.ReviewedAt = TimeHelper.NowVN();
        await _db.SaveChangesAsync();
        await _auditService.LogAsync("Confirm", "PackagePayment", payment.Id.ToString(), "Xác nhận thanh toán.");

        await SendPaymentStatusEmailAsync(
            payment,
            "Xác nhận thanh toán gói tập - CLB Vũ Hổ",
            $"CLB Vũ Hổ đã xác nhận nhận được thanh toán gói tập {payment.PackageName}.\n"
            + $"Mã giao dịch: {payment.ReferenceCode}\n"
            + $"Số tiền: {payment.Amount:N0} đ\n\n"
            + "Cảm ơn bạn đã đăng ký tập luyện tại CLB.");

        TempData["Success"] = $"Đã xác nhận thanh toán {payment.ReferenceCode}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("reject/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? adminNote)
    {
        var payment = await _db.PackagePayments
            .Include(item => item.Member)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (payment == null) return NotFound();
        if (payment.Status != PackagePaymentStatus.AwaitingReview)
        {
            TempData["Error"] = "Chỉ có thể từ chối giao dịch đang chờ admin duyệt.";
            return RedirectToAction(nameof(Index));
        }

        if (adminNote?.Length > 500)
        {
            TempData["Error"] = "Lý do từ chối không được vượt quá 500 ký tự.";
            return RedirectToAction(nameof(Index));
        }

        payment.Status = PackagePaymentStatus.Rejected;
        payment.ReviewedAt = TimeHelper.NowVN();
        payment.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? null : adminNote.Trim();
        await _db.SaveChangesAsync();
        await _auditService.LogAsync("Reject", "PackagePayment", payment.Id.ToString(), "Từ chối thanh toán.");

        var rejectionReason = string.IsNullOrWhiteSpace(payment.AdminNote)
            ? "Vui lòng liên hệ CLB để biết thêm thông tin."
            : $"Lý do: {payment.AdminNote}";
        await SendPaymentStatusEmailAsync(
            payment,
            "Thông báo thanh toán gói tập - CLB Vũ Hổ",
            $"CLB Vũ Hổ chưa thể xác nhận thanh toán gói tập {payment.PackageName}.\n"
            + $"Mã giao dịch: {payment.ReferenceCode}\n"
            + $"{rejectionReason}\n\n"
            + "Vui lòng liên hệ CLB nếu bạn cần hỗ trợ.");

        TempData["Success"] = $"Đã từ chối giao dịch {payment.ReferenceCode}.";
        return RedirectToAction(nameof(Index));
    }

    private async Task SendPaymentStatusEmailAsync(PackagePayment payment, string subject, string body)
    {
        var userId = payment.Member?.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return;

        var email = await _db.Users
            .Where(user => user.Id == userId)
            .Select(user => user.Email)
            .FirstOrDefaultAsync();

        if (!string.IsNullOrWhiteSpace(email))
            await _emailService.SendEmailAsync(email, subject, $"Chào {payment.MemberName},\n\n{body}");
    }
}
