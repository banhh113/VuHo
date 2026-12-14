using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("financial-management")]
[Route("admin/finance")]
public sealed class AdminFinanceController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _users;
    private readonly CloudinaryService _cloudinary;
    private readonly IAuditService _audit;

    public AdminFinanceController(
        AppDbContext db,
        UserManager<IdentityUser> users,
        CloudinaryService cloudinary,
        IAuditService audit)
    {
        _db = db;
        _users = users;
        _cloudinary = cloudinary;
        _audit = audit;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(DateTime? fromDate, DateTime? toDate, string? keyword)
    {
        var today = TimeHelper.NowVN().Date;
        var from = fromDate?.Date ?? new DateTime(today.Year, today.Month, 1);
        var to = toDate?.Date ?? today;
        if (to < from || (to - from).TotalDays > 366)
        {
            TempData["Error"] = "Khoảng ngày không hợp lệ (tối đa 366 ngày).";
            return RedirectToAction(nameof(Index));
        }

        var endExclusive = to.AddDays(1);
        var isAdmin = User.IsInRole("Admin");
        var userId = _users.GetUserId(User) ?? "";
        var model = new FinancialIndexViewModel
        {
            FromDate = from,
            ToDate = to,
            IsAdmin = isAdmin,
            Keyword = keyword
        };

        var rows = new List<FinancialLedgerRowViewModel>();
        decimal refundTotal = 0m;
        if (isAdmin)
        {
            var packageIncome = await _db.PackagePayments.AsNoTracking()
                .Where(payment => payment.Status == PackagePaymentStatus.Confirmed
                    && payment.LinkedOrderId == null
                    && (payment.ReviewedAt ?? payment.CreatedAt) >= from && (payment.ReviewedAt ?? payment.CreatedAt) < endExclusive)
                .Select(payment => new { payment.Id, Date = payment.ReviewedAt ?? payment.CreatedAt, payment.PackageName, payment.Amount })
                .ToListAsync(HttpContext.RequestAborted);
            rows.AddRange(packageIncome.Select(payment => new FinancialLedgerRowViewModel
            {
                Date = payment.Date,
                Type = FinancialEntryType.Income,
                Source = "Gói tập",
                Title = $"Thanh toán gói {payment.PackageName} · #{payment.Id}",
                Amount = payment.Amount,
                Status = "Đã xác nhận",
                SourceUrl = $"/admin/payments/edit/{payment.Id}"
            }));

            var orderIncome = await _db.Orders.AsNoTracking()
                .Where(order => (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Completed)
                    && order.PaidAt >= from && order.PaidAt < endExclusive)
                .Select(order => new { order.Id, PaidAt = order.PaidAt!.Value, order.TotalAmount })
                .ToListAsync(HttpContext.RequestAborted);
            rows.AddRange(orderIncome.Select(order => new FinancialLedgerRowViewModel
            {
                Date = order.PaidAt,
                Type = FinancialEntryType.Income,
                Source = "Bán hàng",
                Title = $"Đơn hàng #{order.Id}",
                Amount = order.TotalAmount,
                Status = "Đã thanh toán",
                SourceUrl = $"/admin/orders/detail/{order.Id}"
            }));

            var refunds = await _db.PackagePayments.AsNoTracking()
                .Where(payment => payment.Status == PackagePaymentStatus.Refunded
                    && payment.RefundReviewedAt >= from && payment.RefundReviewedAt < endExclusive)
                .Select(payment => new { payment.Id, Date = payment.RefundReviewedAt!.Value, payment.PackageName, payment.Amount })
                .ToListAsync(HttpContext.RequestAborted);
            refundTotal = refunds.Sum(item => item.Amount);
            rows.AddRange(refunds.Select(payment => new FinancialLedgerRowViewModel
            {
                Date = payment.Date,
                Type = FinancialEntryType.Expense,
                Source = "Hoàn tiền gói tập",
                Title = $"Hoàn thanh toán gói {payment.PackageName} · #{payment.Id}",
                Amount = payment.Amount,
                Status = "Đã hoàn",
                SourceUrl = $"/admin/payments/edit/{payment.Id}"
            }));
        }

        var entriesQuery = _db.FinancialEntries.AsNoTracking()
            .Where(entry => entry.OccurredAt >= from && entry.OccurredAt < endExclusive);
        if (!isAdmin)
            entriesQuery = entriesQuery.Where(entry => entry.CreatedByUserId == userId);

        var baseIncome = rows.Sum(row => row.Amount);
        var manualIncome = isAdmin
            ? await entriesQuery.Where(entry => entry.Type == FinancialEntryType.Income
                    && entry.Status == FinancialEntryStatus.Approved)
                .SumAsync(entry => (decimal?)entry.Amount, HttpContext.RequestAborted) ?? 0m
            : 0m;
        var approvedExpenses = isAdmin
            ? await entriesQuery.Where(entry => entry.Type == FinancialEntryType.Expense
                    && entry.Status == FinancialEntryStatus.Approved)
                .SumAsync(entry => (decimal?)entry.Amount, HttpContext.RequestAborted) ?? 0m
            : 0m;
        approvedExpenses += refundTotal;
        
if (isAdmin)
{
    // Bước 1: Để EF Core thực hiện GroupBy và Sum trên SQL Server.
    var categoryTotals = await entriesQuery
        .Where(entry =>
            entry.Type == FinancialEntryType.Expense &&
            entry.Status == FinancialEntryStatus.Approved)
        .GroupBy(entry => entry.Category)
        .Select(group => new
        {
            Category = group.Key,
            Amount = group.Sum(entry => entry.Amount)
        })
        .OrderByDescending(item => item.Amount)
        .ToListAsync(HttpContext.RequestAborted);

    // Bước 2: Sau khi dữ liệu đã về bộ nhớ,
    // mới khởi tạo FinancialCategoryTotal.
    model.ExpenseByCategory = categoryTotals
        .Select(item => new FinancialCategoryTotal(
            item.Category,
            item.Amount))
        .ToList();
}

        model.PendingExpenseTotal = await entriesQuery.Where(entry => entry.Type == FinancialEntryType.Expense
                && entry.Status == FinancialEntryStatus.Pending)
            .SumAsync(entry => (decimal?)entry.Amount, HttpContext.RequestAborted) ?? 0m;

        var entries = await entriesQuery
            .OrderByDescending(entry => entry.OccurredAt)
            .Take(1000)
            .ToListAsync(HttpContext.RequestAborted);
        rows.AddRange(entries.Select(entry => new FinancialLedgerRowViewModel
        {
            Date = entry.OccurredAt,
            Type = entry.Type,
            Source = "Ghi nhận thủ công",
            Title = entry.Title,
            Description = entry.Description,
            ReceiptUrl = entry.ReceiptUrl,
            Amount = entry.Amount,
            Status = entry.Status switch
            {
                FinancialEntryStatus.Approved => "Đã duyệt",
                FinancialEntryStatus.Rejected => "Từ chối",
                _ => "Chờ duyệt"
            },
            CreatedBy = entry.CreatedByName,
            EntryId = entry.Id
        }));

        if (isAdmin)
        {
            model.IncomeTotal = baseIncome + manualIncome;
            model.ApprovedExpenseTotal = approvedExpenses;
        }

        var trend = rows.Where(row => row.Source != "Ghi nhận thủ công").GroupBy(row => row.Date.Date)
            .ToDictionary(group => group.Key, group => new FinancialTrendPoint(group.Key,
                group.Where(row => row.Type == FinancialEntryType.Income).Sum(row => row.Amount),
                group.Where(row => row.Type == FinancialEntryType.Expense).Sum(row => row.Amount)));
        var manualTrend = await entriesQuery
            .Where(entry => entry.Status == FinancialEntryStatus.Approved)
            .GroupBy(entry => new { Date = entry.OccurredAt.Date, entry.Type })
            .Select(group => new { group.Key.Date, group.Key.Type, Amount = group.Sum(entry => entry.Amount) })
            .ToListAsync(HttpContext.RequestAborted);
        foreach (var item in manualTrend)
        {
            trend.TryGetValue(item.Date, out var current);
            if (current == null) current = new FinancialTrendPoint(item.Date, 0m, 0m);
            trend[item.Date] = item.Type == FinancialEntryType.Income
                ? current with { Income = current.Income + item.Amount }
                : current with { Expense = current.Expense + item.Amount };
        }
        model.Trend = trend.Values.OrderBy(item => item.Date).ToList();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var search = keyword.Trim();
            rows = rows.Where(row => row.Title.Contains(search, StringComparison.OrdinalIgnoreCase)
                || row.Source.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (row.CreatedBy?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        model.Rows = rows.OrderByDescending(row => row.Date).Take(1000).ToList();

        return View(model);
    }

    [HttpGet("create")]
    public IActionResult Create() => View(new FinancialEntryInputModel());

    [HttpGet("export")]
    public async Task<IActionResult> Export(DateTime? fromDate, DateTime? toDate)
    {
        var today = TimeHelper.NowVN().Date;
        var from = fromDate?.Date ?? new DateTime(today.Year, today.Month, 1);
        var to = toDate?.Date ?? today;
        if (to < from || (to - from).TotalDays > 366) return BadRequest("Khoảng ngày không hợp lệ.");
        var endExclusive = to.AddDays(1);
        var rows = new List<string[]>();
        if (User.IsInRole("Admin"))
        {
            var packages = await _db.PackagePayments.AsNoTracking()
                .Where(payment => payment.Status == PackagePaymentStatus.Confirmed && payment.LinkedOrderId == null
                    && (payment.ReviewedAt ?? payment.CreatedAt) >= from && (payment.ReviewedAt ?? payment.CreatedAt) < endExclusive)
                .Select(payment => new { payment.Id, Date = payment.ReviewedAt ?? payment.CreatedAt, payment.PackageName, payment.Amount })
                .ToListAsync(HttpContext.RequestAborted);
            rows.AddRange(packages.Select(item => new[] { item.Date.ToString("yyyy-MM-dd HH:mm"), "Thu", "Gói tập", $"Thanh toán gói {item.PackageName} #{item.Id}", item.Amount.ToString("0"), "Đã xác nhận", "" }));

            var orders = await _db.Orders.AsNoTracking()
                .Where(order => (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Completed)
                    && order.PaidAt >= from && order.PaidAt < endExclusive)
                .Select(order => new { order.Id, order.PaidAt, order.TotalAmount })
                .ToListAsync(HttpContext.RequestAborted);
            rows.AddRange(orders.Select(item => new[] { item.PaidAt!.Value.ToString("yyyy-MM-dd HH:mm"), "Thu", "Bán hàng", $"Đơn hàng #{item.Id}", item.TotalAmount.ToString("0"), "Đã thanh toán", "" }));

            var refunds = await _db.PackagePayments.AsNoTracking()
                .Where(payment => payment.Status == PackagePaymentStatus.Refunded
                    && payment.RefundReviewedAt >= from && payment.RefundReviewedAt < endExclusive)
                .Select(payment => new { payment.Id, Date = payment.RefundReviewedAt!.Value, payment.PackageName, payment.Amount })
                .ToListAsync(HttpContext.RequestAborted);
            rows.AddRange(refunds.Select(item => new[] { item.Date.ToString("yyyy-MM-dd HH:mm"), "Chi", "Hoàn tiền gói tập", $"Hoàn {item.PackageName} #{item.Id}", item.Amount.ToString("0"), "Đã hoàn", "" }));
        }

        var entriesQuery = _db.FinancialEntries.AsNoTracking()
            .Where(entry => entry.OccurredAt >= from && entry.OccurredAt < endExclusive);
        if (!User.IsInRole("Admin")) entriesQuery = entriesQuery.Where(entry => entry.CreatedByUserId == _users.GetUserId(User));
        var entries = await entriesQuery.OrderBy(entry => entry.OccurredAt).ToListAsync(HttpContext.RequestAborted);
        rows.AddRange(entries.Select(item => new[]
        {
            item.OccurredAt.ToString("yyyy-MM-dd HH:mm"), item.Type == FinancialEntryType.Income ? "Thu" : "Chi",
            item.Category, item.Title, item.Amount.ToString("0"), item.Status.ToString(), item.CreatedByName
        }));

        static string Csv(string value)
        {
            var firstNonWhitespace = value.TrimStart(' ', '\t', '\r', '\n');
            if (firstNonWhitespace.Length > 0 && "=+-@".Contains(firstNonWhitespace[0]))
                value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        var csv = new StringBuilder();
        csv.AppendLine("Ngày,Loại,Danh mục,Nội dung,Số tiền,Trạng thái,Người tạo");
        foreach (var row in rows)
            csv.AppendLine(string.Join(",", row.Select(Csv)));
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),
            "text/csv; charset=utf-8", $"thu-chi-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FinancialEntryInputModel model, IFormFile? receiptFile)
    {
        var isAdmin = User.IsInRole("Admin");
        if (model.Type != FinancialEntryType.Expense)
            return Forbid();
        if (!Enum.IsDefined(model.Type))
            ModelState.AddModelError(nameof(model.Type), "Loại giao dịch không hợp lệ.");
        if (model.OccurredAt > TimeHelper.NowVN())
            ModelState.AddModelError(nameof(model.OccurredAt), "Thời gian phát sinh không được ở tương lai.");
        if (receiptFile is { Length: > 0 }
            && (receiptFile.Length > 5 * 1024 * 1024
                || !new[] { "image/jpeg", "image/png", "image/webp" }.Contains(receiptFile.ContentType, StringComparer.OrdinalIgnoreCase)))
            ModelState.AddModelError(nameof(receiptFile), "Chứng từ chỉ nhận JPG, PNG hoặc WEBP tối đa 5 MB.");
        if (!ModelState.IsValid) return View(model);

        var userId = _users.GetUserId(User);
        var user = await _users.GetUserAsync(User);
        if (string.IsNullOrWhiteSpace(userId) || user == null) return Challenge();

        string? receiptUrl = null;
        if (receiptFile is { Length: > 0 })
            receiptUrl = await _cloudinary.UploadAsync(receiptFile, "clb-vo/finance-receipts");

        var now = TimeHelper.NowVN();
        var entry = new FinancialEntry
        {
            Type = model.Type,
            Status = isAdmin ? FinancialEntryStatus.Approved : FinancialEntryStatus.Pending,
            Category = model.Category.Trim(),
            Title = model.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            Amount = model.Amount,
            OccurredAt = model.OccurredAt,
            ReceiptUrl = receiptUrl,
            CreatedByUserId = userId,
            CreatedByName = user.Email ?? user.UserName ?? "Tài khoản",
            CreatedAt = now,
            ReviewedByUserId = isAdmin ? userId : null,
            ReviewedByName = isAdmin ? (user.Email ?? user.UserName) : null,
            ReviewedAt = isAdmin ? now : null
        };
        _db.FinancialEntries.Add(entry);
        await _db.SaveChangesAsync(HttpContext.RequestAborted);
        await _audit.LogAsync("Create", "FinancialEntry", entry.Id.ToString(),
            $"Tạo {(entry.Type == FinancialEntryType.Income ? "khoản thu" : "đề xuất chi phí")} {entry.Amount:N0}đ.");
        TempData["Success"] = entry.Status == FinancialEntryStatus.Approved
            ? "Đã ghi nhận giao dịch."
            : "Đã gửi đề xuất chi phí, chờ Admin duyệt.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("review/{id:long}")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(long id, bool approve, string? note)
    {
        if (note?.Length > 1000)
        {
            TempData["Error"] = "Ghi chú duyệt không được vượt quá 1000 ký tự.";
            return RedirectToAction(nameof(Index));
        }

        var entry = await _db.FinancialEntries.FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (entry == null) return NotFound();
        if (entry.Status != FinancialEntryStatus.Pending)
        {
            TempData["Error"] = "Giao dịch này đã được xử lý.";
            return RedirectToAction(nameof(Index));
        }

        entry.Status = approve ? FinancialEntryStatus.Approved : FinancialEntryStatus.Rejected;
        entry.ReviewedByUserId = _users.GetUserId(User);
        entry.ReviewedByName = User.Identity?.Name;
        entry.ReviewedAt = TimeHelper.NowVN();
        entry.ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        try
        {
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Giao dịch vừa được Admin khác xử lý. Tải lại danh sách để xem trạng thái mới.";
            return RedirectToAction(nameof(Index));
        }

        await _audit.LogAsync(approve ? "Approve" : "Reject", "FinancialEntry", entry.Id.ToString(),
            $"Admin {(approve ? "duyệt" : "từ chối")} khoản chi {entry.Amount:N0}đ.");
        TempData["Success"] = approve ? "Đã duyệt khoản chi." : "Đã từ chối khoản chi.";
        return RedirectToAction(nameof(Index));
    }
}
