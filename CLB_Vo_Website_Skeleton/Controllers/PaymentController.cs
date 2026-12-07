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
[TypeFilter(typeof(RequireCurrentPoliciesFilter))]
[Route("thanh-toan")]
public class PaymentController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly INotificationService _notificationService;

    public PaymentController(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        INotificationService notificationService)
    {
        _db = db;
        _userManager = userManager;
        _notificationService = notificationService;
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

        var existingPayment = await _db.PackagePayments.FirstOrDefaultAsync(payment =>
            payment.MemberId == member.Id
            && payment.PackageId == package.Id
            && (payment.Status == PackagePaymentStatus.AwaitingTransfer
                || payment.Status == PackagePaymentStatus.AwaitingReview));
        if (existingPayment != null)
            return RedirectToAction(nameof(Details), new { id = existingPayment.Id });

        var bankAccount = await _db.BankAccounts.FirstOrDefaultAsync(account => account.IsActive);
        if (bankAccount == null)
        {
            TempData["Error"] = "CLB chưa thiết lập tài khoản nhận thanh toán. Vui lòng liên hệ CLB.";
            return RedirectToAction("Index", "Packages");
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
        await _db.SaveChangesAsync();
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
}