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
[RequireRolePermission("member-payments")]
[RequireCurrentPolicies]
[Route("thanh-toan")]
public class PaymentController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly INotificationService _notificationService;
    private readonly IAuditService _auditService;

    public PaymentController(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        INotificationService notificationService,
        IAuditService auditService)
    {
        _db = db;
        _userManager = userManager;
        _notificationService = notificationService;
        _auditService = auditService;
    }

    [HttpPost("goi-tap/{packageId:int}/tao")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartPackagePayment(int packageId)
    {
        var userId = _userManager.GetUserId(User);
        if (userId == null) return Challenge();

        var member = await _db.Members.FirstOrDefaultAsync(item => item.UserId == userId);
        if (member == null)
        {
            TempData["Error"] = "Tài khoản chưa có hồ sơ võ sinh liên kết. Vui lòng liên hệ CLB.";
            return RedirectToAction("Index", "Packages");
        }

        var package = await _db.TrainingPackages
            .FirstOrDefaultAsync(item => item.Id == packageId && item.IsActive);
        if (package == null) return NotFound();

        var bankAccount = await _db.BankAccounts.FirstOrDefaultAsync(account => account.IsActive);
        if (bankAccount == null)
        {
            TempData["Error"] = "CLB chưa thiết lập tài khoản nhận thanh toán. Vui lòng liên hệ CLB.";
            return RedirectToAction("Index", "Packages");
        }

        // Đợt 11/đợt 3: kiểm tra trùng + tạo phải nằm trong CÙNG transaction Serializable
        // để double-click/gửi đồng thời không sinh 2 yêu cầu thanh toán cho cùng
        // Member+Package. Giá/tên gói chốt tại thời điểm tạo (PackageName/Amount).
        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted);
        var existingPayment = await _db.PackagePayments.FirstOrDefaultAsync(payment =>
            payment.MemberId == member.Id
            && payment.PackageId == package.Id
            && (payment.Status == PackagePaymentStatus.AwaitingTransfer
                || payment.Status == PackagePaymentStatus.AwaitingReview),
            HttpContext.RequestAborted);
        if (existingPayment != null)
        {
            await transaction.CommitAsync(HttpContext.RequestAborted);
            return RedirectToAction(nameof(Details), new { id = existingPayment.Id });
        }

        var payment = new PackagePayment
        {
            MemberId = member.Id,
            MemberName = member.FullName,
            PackageId = package.Id,
            PackageName = package.Name,
            Amount = package.PricePerMonth,
            ReferenceCode = $"VH{Guid.NewGuid().ToString("N")[..18].ToUpperInvariant()}",
            BankCode = bankAccount.BankCode,
            BankName = bankAccount.BankName,
            AccountNumber = bankAccount.AccountNumber,
            AccountName = bankAccount.AccountName,
            QrImageUrl = bankAccount.QrImageUrl
        };

        _db.PackagePayments.Add(payment);
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        return RedirectToAction(nameof(Details), new { id = payment.Id });
    }

    [HttpGet("yeu-cau/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var userId = _userManager.GetUserId(User);
        if (userId == null) return Challenge();

        var payment = await _db.PackagePayments
            .Include(item => item.Member)
            .FirstOrDefaultAsync(item => item.Id == id && item.Member!.UserId == userId);
        if (payment == null) return NotFound();

        ViewBag.QrUrl = string.IsNullOrWhiteSpace(payment.QrImageUrl)
            ? VietQrHelper.GenerateQrUrl(
                payment.BankCode,
                payment.AccountNumber,
                payment.AccountName,
                payment.Amount,
                $"THANH TOAN {payment.ReferenceCode}")
            : payment.QrImageUrl;

        return View("PayPackage", payment);
    }

    [HttpPost("yeu-cau/{id:int}/da-chuyen")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitTransfer(int id)
    {
        var userId = _userManager.GetUserId(User);
        if (userId == null) return Challenge();

        var payment = await _db.PackagePayments
            .Include(item => item.Member)
            .FirstOrDefaultAsync(item => item.Id == id && item.Member!.UserId == userId);
        if (payment == null) return NotFound();
        if (payment.Status != PackagePaymentStatus.AwaitingTransfer)
        {
            TempData["Error"] = "Yêu cầu thanh toán này đã được gửi hoặc xử lý.";
            return RedirectToAction(nameof(Details), new { id });
        }

        payment.Status = PackagePaymentStatus.AwaitingReview;
        payment.SubmittedAt = TimeHelper.NowVN();
        await _db.SaveChangesAsync();

        await _notificationService.NotifyPermissionHoldersAsync(
            "payment-management",
            "Có khoản thanh toán chờ xác nhận",
            $"{payment.MemberName} đã gửi xác nhận chuyển khoản gói {payment.PackageName}, số tiền {payment.Amount:N0} đ.",
            AdminNotificationUrls.Payments,
            HttpContext.RequestAborted);

        TempData["Success"] = "Đã gửi xác nhận chuyển khoản. CLB sẽ kiểm tra và phản hồi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("yeu-cau/{id:int}/hoan-tien")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestRefund(int id, string? reason)
    {
        var userId = _userManager.GetUserId(User);
        if (userId == null) return Challenge();
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5 || reason.Length > 500)
        {
            TempData["Error"] = "Lý do hoàn tiền cần từ 5 đến 500 ký tự.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted);
        var payment = await _db.PackagePayments.Include(item => item.Member)
            .FirstOrDefaultAsync(item => item.Id == id && item.Member!.UserId == userId, HttpContext.RequestAborted);
        if (payment == null) return NotFound();
        if (payment.Status != PackagePaymentStatus.Confirmed)
        {
            TempData["Error"] = "Chỉ có thể yêu cầu hoàn tiền với thanh toán đã được xác nhận.";
            return RedirectToAction(nameof(Details), new { id });
        }

        payment.Status = PackagePaymentStatus.RefundRequested;
        payment.RefundReason = reason.Trim();
        payment.RefundRequestedAt = TimeHelper.NowVN();
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("RequestRefund", "PackagePayment", id.ToString(), "Hội viên gửi yêu cầu hoàn tiền.");
        await _notificationService.NotifyPermissionHoldersAsync("payment-management", "Yêu cầu hoàn tiền gói tập",
            $"{payment.MemberName} yêu cầu hoàn {payment.Amount:N0} đ cho giao dịch {payment.ReferenceCode}.",
            AdminNotificationUrls.Payments, HttpContext.RequestAborted);
        TempData["Success"] = "Đã gửi yêu cầu hoàn tiền. CLB sẽ xem xét và phản hồi.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
