using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("payment-management")]
[Route("admin/payments")]
public class AdminPaymentsController : Controller
{
    private readonly AppDbContext _db;

    public AdminPaymentsController(AppDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index(PackagePaymentStatus? status)
    {
        var query = _db.PackagePayments
            .Include(payment => payment.Member)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(payment => payment.Status == status.Value);

        ViewBag.StatusFilter = status?.ToString();
        return View(await query.OrderByDescending(payment => payment.CreatedAt).ToListAsync());
    }

    [HttpPost("confirm/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(int id)
    {
        var payment = await _db.PackagePayments.FindAsync(id);
        if (payment == null) return NotFound();
        if (payment.Status != PackagePaymentStatus.AwaitingReview)
        {
            TempData["Error"] = "Chỉ có thể xác nhận giao dịch đang chờ admin duyệt.";
            return RedirectToAction(nameof(Index));
        }

        payment.Status = PackagePaymentStatus.Confirmed;
        payment.ReviewedAt = TimeHelper.NowVN();
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Đã xác nhận thanh toán {payment.ReferenceCode}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("reject/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? adminNote)
    {
        var payment = await _db.PackagePayments.FindAsync(id);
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

        TempData["Success"] = $"Đã từ chối giao dịch {payment.ReferenceCode}.";
        return RedirectToAction(nameof(Index));
    }
}
