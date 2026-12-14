using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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
        ViewBag.IsAdmin = User.IsInRole("Admin");
        return View(payments);
    }

    [HttpPost("confirm/{id:int}")]
    [Authorize(Roles = "Admin,Staff")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(int id)
    {
        var payment = await _db.PackagePayments
            .Include(item => item.Member)
            .Include(item => item.LinkedOrder)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (payment == null) return NotFound();
        if (payment.Status != PackagePaymentStatus.AwaitingReview)
        {
            TempData["Error"] = "Chỉ có thể xác nhận giao dịch đang chờ admin duyệt.";
            return RedirectToAction(nameof(Index));
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        if (payment.LinkedOrder != null && payment.LinkedOrder.Status != OrderStatus.Completed)
        {
            var confirmedAt = TimeHelper.NowVN();
            var updatedOrderCount = await _db.Orders
                .Where(order => order.Id == payment.LinkedOrderId && order.Status != OrderStatus.Cancelled)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(order => order.Status, OrderStatus.Paid)
                    .SetProperty(order => order.PaidAt, order => order.PaidAt ?? confirmedAt));
            if (updatedOrderCount == 0)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Đơn hàng liên kết đã hủy hoặc không còn tồn tại. Hãy gỡ liên kết trước khi xác nhận thanh toán.";
                return RedirectToAction(nameof(Index));
            }
        }

        payment.Status = PackagePaymentStatus.Confirmed;
        payment.ReviewedAt = TimeHelper.NowVN();

        // AUD-01: kích hoạt gói tập trong CÙNG transaction (idempotent theo thanh toán).
        // Thanh toán phụ kiện (không có Member/Package liên kết) thì bỏ qua kích hoạt.
        MemberSubscription? activatedSub = null;
        string? activationNote = null;
        if (payment.MemberId != null && payment.PackageId != null)
        {
            var activation = new SubscriptionActivationService(_db);
            try
            {
                var (sub, created) = await activation.ActivateForPaymentAsync(payment, HttpContext.RequestAborted);
                activatedSub = sub;
                activationNote = created
                    ? $"Đã kích hoạt gói “{payment.PackageName}” ({sub.TotalSessions} buổi, đến {sub.EndDate:dd/MM/yyyy})."
                    : "Gói của thanh toán này đã được kích hoạt trước đó (chống trùng).";
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        if (activatedSub != null && payment.MemberId != null)
        {
            var memberUserId = await _db.Members.AsNoTracking()
                .Where(m => m.Id == payment.MemberId.Value)
                .Select(m => m.UserId)
                .FirstOrDefaultAsync(HttpContext.RequestAborted);
            if (!string.IsNullOrWhiteSpace(memberUserId) && !string.IsNullOrWhiteSpace(activationNote))
            {
                try
                {
                    await _notificationService.NotifyUserAsync(memberUserId,
                        "Gói tập đã được kích hoạt",
                        $"CLB đã xác nhận thanh toán “{payment.PackageName}”. {activationNote}",
                        "/portal", HttpContext.RequestAborted);
                }
                catch { /* thông báo lỗi không được làm hỏng xác nhận thanh toán */ }
            }
        }
        await _auditService.LogAsync("Confirm", "PackagePayment", payment.Id.ToString(), "Xác nhận thanh toán.");
        if (payment.LinkedOrder != null)
            await _auditService.LogAsync("UpdateStatus", "Order", payment.LinkedOrder.Id.ToString(),
                "Đơn hàng được tự động chuyển sang đã thanh toán từ thanh toán liên kết.");

        await SendPaymentStatusEmailAsync(
            payment,
            "Xác nhận thanh toán gói tập - CLB Vũ Hổ",
            $"CLB Vũ Hổ đã xác nhận nhận được thanh toán gói tập {payment.PackageName}.\n"
            + $"Mã giao dịch: {payment.ReferenceCode}\n"
            + $"Số tiền: {payment.Amount:N0} đ\n\n"
            + "Cảm ơn bạn đã đăng ký tập luyện tại CLB.");

        TempData["Success"] = $"Đã xác nhận thanh toán {payment.ReferenceCode}." +
            (string.IsNullOrWhiteSpace(activationNote) ? "" : $" {activationNote}");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("reject/{id:int}")]
    [Authorize(Roles = "Admin,Staff")]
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

    [HttpPost("refund/{id:int}/approve")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveRefund(int id, string? adminNote)
    {
        if (adminNote?.Length > 500) { TempData["Error"] = "Ghi chú tối đa 500 ký tự."; return RedirectToAction(nameof(Edit), new { id }); }
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted);
        var payment = await _db.PackagePayments.Include(item => item.Member)
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (payment == null) return NotFound();
        if (payment.Status != PackagePaymentStatus.RefundRequested)
        {
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            TempData["Error"] = "Yêu cầu hoàn tiền đã được xử lý hoặc không còn hợp lệ.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        payment.Status = PackagePaymentStatus.Refunded;
        payment.RefundReviewedAt = TimeHelper.NowVN();
        payment.RefundReviewedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        payment.RefundReviewedByName = User.Identity?.Name;
        payment.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? "Đã hoàn tiền" : adminNote.Trim();
        // AUD-01/refund: hủy đúng gói do chính thanh toán này kích hoạt (SourcePaymentId)
        // trước; chỉ khi thanh toán CHƯA TỪNG có subscription nguồn ở BẤT KỲ trạng thái
        // nào (dữ liệu cũ trước đợt master fix) mới dùng heuristic theo
        // Member+Package+ngày tạo. Nếu gói nguồn đã Paused/Cancelled/Expired thì KHÔNG
        // fallback — tránh hủy nhầm một gói Active khác cùng Member/Package.
        var subscriptions = await _db.MemberSubscriptions
            .Where(subscription => subscription.SourcePaymentId == payment.Id
                && subscription.Status == SubscriptionStatus.Active)
            .ToListAsync(HttpContext.RequestAborted);
        var hasSourceSubscription = subscriptions.Count > 0
            || await _db.MemberSubscriptions.AnyAsync(
                subscription => subscription.SourcePaymentId == payment.Id,
                HttpContext.RequestAborted);
        if (!hasSourceSubscription && payment.MemberId != null && payment.PackageId != null)
        {
            subscriptions = await _db.MemberSubscriptions.Where(subscription =>
                    subscription.MemberId == payment.MemberId
                    && subscription.PackageId == payment.PackageId && subscription.Status == SubscriptionStatus.Active
                    && subscription.CreatedAt >= payment.CreatedAt)
                .OrderByDescending(subscription => subscription.CreatedAt).Take(1)
                .ToListAsync(HttpContext.RequestAborted);
        }
        foreach (var subscription in subscriptions) subscription.Status = SubscriptionStatus.Cancelled;
        try
        {
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            // AUD-09: gói vừa bị sửa bởi thao tác song song (RowVersion) — báo rõ
            // để Admin tải lại trang thay vì lỗi hệ thống 500.
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            TempData["Error"] = "Dữ liệu gói tập vừa được thay đổi bởi thao tác khác. Vui lòng tải lại trang và thử lại.";
            return RedirectToAction(nameof(Edit), new { id });
        }
        await transaction.CommitAsync(HttpContext.RequestAborted);

        await _auditService.LogAsync("ApproveRefund", "PackagePayment", id.ToString(),
            $"Duyệt hoàn {payment.Amount:N0}đ; hủy {subscriptions.Count} gói tập đang hoạt động. {payment.AdminNote}");
        if (!string.IsNullOrWhiteSpace(payment.Member?.UserId))
            await _notificationService.NotifyUserAsync(payment.Member.UserId, "Yêu cầu hoàn tiền đã được duyệt",
                $"Khoản {payment.Amount:N0}đ cho giao dịch {payment.ReferenceCode} đã được ghi nhận hoàn. Gói tập liên quan đã bị hủy.", "/portal", HttpContext.RequestAborted);
        TempData["Success"] = "Đã ghi nhận hoàn tiền và hủy gói tập liên quan.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost("refund/{id:int}/reject")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectRefund(int id, string? adminNote)
    {
        if (string.IsNullOrWhiteSpace(adminNote) || adminNote.Trim().Length < 3 || adminNote.Length > 500)
        { TempData["Error"] = "Cần nhập lý do từ chối (3–500 ký tự)."; return RedirectToAction(nameof(Edit), new { id }); }
        var payment = await _db.PackagePayments.FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (payment == null) return NotFound();
        if (payment.Status != PackagePaymentStatus.RefundRequested)
        { TempData["Error"] = "Yêu cầu hoàn tiền đã được xử lý."; return RedirectToAction(nameof(Edit), new { id }); }
        payment.Status = PackagePaymentStatus.Confirmed;
        payment.RefundReviewedAt = TimeHelper.NowVN();
        payment.RefundReviewedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        payment.RefundReviewedByName = User.Identity?.Name;
        payment.AdminNote = adminNote.Trim();
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await _auditService.LogAsync("RejectRefund", "PackagePayment", id.ToString(), $"Từ chối yêu cầu hoàn tiền: {payment.AdminNote}");
        TempData["Success"] = "Đã từ chối yêu cầu hoàn tiền.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpGet("edit/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var payment = await _db.PackagePayments.FirstOrDefaultAsync(item => item.Id == id);
        if (payment == null) return NotFound();

        var model = new AdminPaymentEditViewModel
        {
            Id = payment.Id,
            MemberId = payment.MemberId,
            PackageId = payment.PackageId,
            LinkedOrderId = payment.LinkedOrderId,
            MemberName = payment.MemberName,
            PackageName = payment.PackageName,
            Amount = payment.Amount,
            ReferenceCode = payment.ReferenceCode,
            BankCode = payment.BankCode,
            BankName = payment.BankName,
            AccountNumber = payment.AccountNumber,
            AccountName = payment.AccountName,
            QrImageUrl = payment.QrImageUrl,
            SubmittedAt = payment.SubmittedAt,
            ReviewedAt = payment.ReviewedAt,
            AdminNote = payment.AdminNote,
            Status = payment.Status.ToString(),
            IsConfirmed = payment.Status == PackagePaymentStatus.Confirmed,
            RefundReason = payment.RefundReason,
            RefundRequestedAt = payment.RefundRequestedAt,
            RefundReviewedAt = payment.RefundReviewedAt,
            RefundReviewedByName = payment.RefundReviewedByName
        };

        await PopulatePaymentEditOptionsAsync(model);
        return View(model);
    }

    [HttpPost("edit/{id:int}")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AdminPaymentEditViewModel model)
    {
        if (id != model.Id) return NotFound();

        var payment = await _db.PackagePayments.FirstOrDefaultAsync(item => item.Id == id);
        if (payment == null) return NotFound();
        if (payment.Status is PackagePaymentStatus.RefundRequested or PackagePaymentStatus.Refunded)
        {
            TempData["Error"] = "Không thể sửa giao dịch đang chờ hoặc đã hoàn tiền để giữ nguyên lịch sử.";
            return RedirectToAction(nameof(Index));
        }

        if (payment.Status == PackagePaymentStatus.Confirmed && model.LinkedOrderId != payment.LinkedOrderId)
            ModelState.AddModelError(nameof(model.LinkedOrderId), "Không thể đổi liên kết sau khi đã xác nhận thanh toán.");

        var normalizedReferenceCode = model.ReferenceCode?.Trim();
        if (!string.IsNullOrWhiteSpace(normalizedReferenceCode)
            && await _db.PackagePayments.AnyAsync(other =>
                other.Id != id && other.ReferenceCode == normalizedReferenceCode))
            ModelState.AddModelError(nameof(model.ReferenceCode), "Mã giao dịch này đã được sử dụng.");

        if (model.MemberId.HasValue
            && !await _db.Members.IgnoreQueryFilters().AnyAsync(member => member.Id == model.MemberId.Value))
            ModelState.AddModelError(nameof(model.MemberId), "Hội viên không tồn tại.");
        if (model.PackageId.HasValue
            && !await _db.TrainingPackages.AnyAsync(package => package.Id == model.PackageId.Value))
            ModelState.AddModelError(nameof(model.PackageId), "Gói tập không tồn tại.");

        Order? linkedOrder = null;
        if (model.LinkedOrderId.HasValue)
        {
            linkedOrder = await _db.Orders.IgnoreQueryFilters()
                .FirstOrDefaultAsync(order => order.Id == model.LinkedOrderId.Value);
            if (linkedOrder == null)
                ModelState.AddModelError(nameof(model.LinkedOrderId), "Đơn hàng liên kết không tồn tại.");
            else if (!model.MemberId.HasValue || linkedOrder.MemberId != model.MemberId)
                ModelState.AddModelError(nameof(model.LinkedOrderId), "Chỉ liên kết đơn hàng của cùng hội viên.");
            else if (linkedOrder.Status == OrderStatus.Cancelled
                && !(payment.Status == PackagePaymentStatus.Confirmed && linkedOrder.Id == payment.LinkedOrderId))
                ModelState.AddModelError(nameof(model.LinkedOrderId), "Không thể liên kết đơn hàng đã hủy.");
            else if (await _db.PackagePayments.AnyAsync(other =>
                other.Id != id && other.LinkedOrderId == model.LinkedOrderId))
                ModelState.AddModelError(nameof(model.LinkedOrderId), "Đơn hàng đã được liên kết với thanh toán khác.");
        }

        if (!ModelState.IsValid)
        {
            model.Status = payment.Status.ToString();
            model.IsConfirmed = payment.Status == PackagePaymentStatus.Confirmed;
            await PopulatePaymentEditOptionsAsync(model);
            return View(model);
        }

        payment.MemberId = model.MemberId;
        payment.PackageId = model.PackageId;
        payment.LinkedOrderId = model.LinkedOrderId;
        payment.MemberName = model.MemberName.Trim();
        payment.PackageName = model.PackageName.Trim();
        payment.Amount = model.Amount;
        payment.ReferenceCode = normalizedReferenceCode
            ?? throw new InvalidOperationException("Mã giao dịch đã kiểm tra nhưng không còn giá trị.");
        payment.BankCode = model.BankCode.Trim();
        payment.BankName = model.BankName.Trim();
        payment.AccountNumber = model.AccountNumber.Trim();
        payment.AccountName = model.AccountName.Trim();
        payment.QrImageUrl = string.IsNullOrWhiteSpace(model.QrImageUrl) ? null : model.QrImageUrl.Trim();
        payment.SubmittedAt = model.SubmittedAt;
        payment.ReviewedAt = model.ReviewedAt;
        payment.AdminNote = string.IsNullOrWhiteSpace(model.AdminNote) ? null : model.AdminNote.Trim();

        await _db.SaveChangesAsync();
        await _auditService.LogAsync("Update", "PackagePayment", payment.Id.ToString(),
            "Admin đã cập nhật thông tin thanh toán.");
        TempData["Success"] = "Đã cập nhật thông tin thanh toán.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulatePaymentEditOptionsAsync(AdminPaymentEditViewModel model)
    {
        model.Members = await _db.Members.IgnoreQueryFilters()
            .OrderBy(member => member.FullName)
            .Select(member => new SelectListItem(member.FullName, member.Id.ToString()))
            .ToListAsync();
        model.Packages = await _db.TrainingPackages
            .OrderBy(package => package.Name)
            .Select(package => new SelectListItem(package.Name, package.Id.ToString()))
            .ToListAsync();

        var linkedOrderIds = await _db.PackagePayments
            .Where(payment => payment.LinkedOrderId != null && payment.Id != model.Id)
            .Select(payment => payment.LinkedOrderId!.Value)
            .ToArrayAsync();
        var orders = await _db.Orders.IgnoreQueryFilters()
            .Where(order => ((model.MemberId.HasValue && order.MemberId == model.MemberId) || order.Id == model.LinkedOrderId)
                && (order.Status != OrderStatus.Cancelled || (model.IsConfirmed && order.Id == model.LinkedOrderId))
                && !linkedOrderIds.Contains(order.Id))
            .OrderByDescending(order => order.CreatedAt)
            .Select(order => new
            {
                order.Id,
                MemberName = order.Member == null ? null : order.Member.FullName,
                order.TotalAmount
            })
            .ToListAsync();
        model.Orders = orders.Select(order => new SelectListItem(
            $"#{order.Id} · {order.MemberName ?? "Khách lẻ"} · {order.TotalAmount:N0} đ",
            order.Id.ToString())).ToList();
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
