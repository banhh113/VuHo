using System.Globalization;
using System.Text;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireAnyReportsPermission]
[Route("admin/reports")]
public class AdminReportsController : Controller
{
    private const int MaximumRangeYears = 5;
    private readonly AppDbContext _db;

    public AdminReportsController(AppDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index(DateTime? startDate, DateTime? endDate)
    {
        var now = TimeHelper.NowVN();
        var range = ResolveRange(startDate, endDate, now);
        if (!range.IsValid)
        {
            ModelState.AddModelError(string.Empty, range.Error!);
            range = ResolveRange(null, null, now);
        }

        var start = range.Start;
        var endExclusive = range.End.AddDays(1);
        var monthlyRevenue = await GetMonthlyRevenueAsync(start, endExclusive);
        var topProducts = await _db.OrderItems
            .AsNoTracking()
            .Where(item => item.Order != null
                && (item.Order.Status == OrderStatus.Paid || item.Order.Status == OrderStatus.Completed)
                && item.Order.PaidAt >= start && item.Order.PaidAt < endExclusive)
            .GroupBy(item => item.ProductName)
            .Select(group => new ProductSalesRow
            {
                Name = group.Key,
                Quantity = group.Sum(item => item.Quantity),
                Revenue = group.Sum(item => item.UnitPrice * item.Quantity)
            })
            .OrderByDescending(item => item.Quantity)
            .ThenByDescending(item => item.Revenue)
            .Take(5)
            .ToListAsync();

        var subscriptionsEnding = await _db.MemberSubscriptions
            .AsNoTracking()
            .Where(subscription => subscription.Status != SubscriptionStatus.Cancelled
                && subscription.EndDate >= start && subscription.EndDate < endExclusive)
            .Select(subscription => new { subscription.MemberId, subscription.EndDate })
            .ToListAsync();

        var endingMemberIds = subscriptionsEnding.Select(subscription => subscription.MemberId).Distinct().ToList();
        var laterSubscriptions = await _db.MemberSubscriptions
            .AsNoTracking()
            .Where(subscription => endingMemberIds.Contains(subscription.MemberId))
            .Select(subscription => new { subscription.MemberId, subscription.StartDate })
            .ToListAsync();
        var renewalCount = subscriptionsEnding.Count(ending => laterSubscriptions.Any(later =>
            later.MemberId == ending.MemberId
            && later.StartDate >= ending.EndDate
            && later.StartDate <= ending.EndDate.AddDays(30)));

        var conversions = await GetMemberConversionsAsync(start, endExclusive);
        var firstConversionPerMember = conversions
            .GroupBy(conversion => conversion.MemberId)
            .Select(group => group.OrderBy(conversion => conversion.JoinedAt).First())
            .ToList();

        var today = now.Date;
        var attendanceStart = today.AddDays(-29);
        var attendanceCounts = await _db.AttendanceRecords
            .AsNoTracking()
            .Where(attendance => attendance.CheckInTime >= attendanceStart
                && attendance.CheckInTime < today.AddDays(1))
            .GroupBy(attendance => new
            {
                attendance.CheckInTime.Year,
                attendance.CheckInTime.Month,
                attendance.CheckInTime.Day
            })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                group.Key.Day,
                Count = group.Count()
            })
            .ToListAsync();

        var attendanceByDate = attendanceCounts.ToDictionary(
            item => new DateTime(item.Year, item.Month, item.Day),
            item => item.Count);
        var attendanceLabels = Enumerable.Range(0, 30)
            .Select(offset => attendanceStart.AddDays(offset))
            .ToList();
        var attendanceValues = attendanceLabels
            .Select(date => attendanceByDate.TryGetValue(date, out var count) ? count : 0)
            .ToList();

        var firstMonth = new DateTime(start.Year, start.Month, 1);
        var lastMonth = new DateTime(range.End.Year, range.End.Month, 1);
        var months = new List<DateTime>();
        for (var month = firstMonth; month <= lastMonth; month = month.AddMonths(1))
            months.Add(month);

        var revenueByMonth = monthlyRevenue.ToDictionary(row => row.Month);
        var membersByMonth = firstConversionPerMember
            .GroupBy(conversion => new DateTime(conversion.JoinedAt.Year, conversion.JoinedAt.Month, 1))
            .ToDictionary(group => group.Key, group => group.Count());

        var model = new AdminReportsViewModel
        {
            StartDate = start,
            EndDate = range.End,
            RevenueLabels = months.Select(month => month.ToString("MM/yyyy", CultureInfo.InvariantCulture)).ToList(),
            PackageRevenue = months.Select(month =>
                revenueByMonth.TryGetValue(month, out var revenue) ? revenue.PackageRevenue : 0m).ToList(),
            StoreRevenue = months.Select(month =>
                revenueByMonth.TryGetValue(month, out var revenue) ? revenue.StoreRevenue : 0m).ToList(),
            ProductNames = topProducts.Select(product => product.Name).ToList(),
            ProductQuantities = topProducts.Select(product => product.Quantity).ToList(),
            ProductRevenues = topProducts.Select(product => product.Revenue).ToList(),
            RenewalCount = renewalCount,
            NonRenewalCount = subscriptionsEnding.Count - renewalCount,
            EndingSubscriptionCount = subscriptionsEnding.Count,
            AttendanceLabels = attendanceLabels.Select(date => date.ToString("dd/MM")).ToList(),
            AttendanceValues = attendanceValues,
            AttendanceLast7Days = attendanceValues.TakeLast(7).Sum(),
            AttendanceLast30Days = attendanceValues.Sum(),
            NewMemberLabels = months.Select(month => month.ToString("MM/yyyy", CultureInfo.InvariantCulture)).ToList(),
            NewMemberCounts = months.Select(month =>
                membersByMonth.TryGetValue(month, out var count) ? count : 0).ToList()
        };

        return View(model);
    }

    [HttpGet("export/monthly-revenue")]
    public async Task<IActionResult> ExportMonthlyRevenue(DateTime? startDate, DateTime? endDate)
    {
        var range = ResolveRange(startDate, endDate, TimeHelper.NowVN());
        if (!range.IsValid) return BadRequest(range.Error);

        var rows = await GetMonthlyRevenueAsync(range.Start, range.End.AddDays(1));
        var csv = new List<string[]>
        {
            new[] { "Tháng", "Doanh thu gói tập (VNĐ)", "Doanh thu cửa hàng (VNĐ)", "Tổng doanh thu (VNĐ)" }
        };
        for (var month = new DateTime(range.Start.Year, range.Start.Month, 1);
             month <= new DateTime(range.End.Year, range.End.Month, 1);
             month = month.AddMonths(1))
        {
            var row = rows.FirstOrDefault(item => item.Month == month);
            var packageRevenue = row?.PackageRevenue ?? 0m;
            var storeRevenue = row?.StoreRevenue ?? 0m;
            csv.Add(new[]
            {
                month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                packageRevenue.ToString("0", CultureInfo.InvariantCulture),
                storeRevenue.ToString("0", CultureInfo.InvariantCulture),
                (packageRevenue + storeRevenue).ToString("0", CultureInfo.InvariantCulture)
            });
        }

        return CsvFile(csv, $"doanh-thu-thang-{range.Start:yyyyMMdd}-{range.End:yyyyMMdd}.csv");
    }

    [HttpGet("export/attendance")]
    public async Task<IActionResult> ExportAttendance(DateTime? startDate, DateTime? endDate)
    {
        var range = ResolveRange(startDate, endDate, TimeHelper.NowVN());
        if (!range.IsValid) return BadRequest(range.Error);

        var records = await _db.AttendanceRecords
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(attendance => attendance.CheckInTime >= range.Start
                && attendance.CheckInTime < range.End.AddDays(1))
            .Include(attendance => attendance.Member)
            .OrderBy(attendance => attendance.CheckInTime)
            .ToListAsync();

        var rows = new List<string[]>
        {
            new[] { "Mã điểm danh", "Thời gian", "Mã hội viên", "Họ tên", "Ghi chú" }
        };
        rows.AddRange(records.Select(record => new[]
        {
            record.Id.ToString(CultureInfo.InvariantCulture),
            record.CheckInTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            record.MemberId.ToString(CultureInfo.InvariantCulture),
            record.Member?.FullName ?? "",
            record.Note ?? ""
        }));

        return CsvFile(rows, $"diem-danh-{range.Start:yyyyMMdd}-{range.End:yyyyMMdd}.csv");
    }

    [HttpGet("export/members")]
    public async Task<IActionResult> ExportMembers(DateTime? startDate, DateTime? endDate)
    {
        var range = ResolveRange(startDate, endDate, TimeHelper.NowVN());
        if (!range.IsValid) return BadRequest(range.Error);

        var conversions = await GetMemberConversionsAsync(range.Start, range.End.AddDays(1));
        var rows = new List<string[]>
        {
            new[] { "Mã hội viên", "Ngày chuyển đổi", "Họ tên", "Vai trò", "Phân lớp", "Điện thoại", "Email" }
        };
        rows.AddRange(conversions
            .GroupBy(conversion => conversion.MemberId)
            .Select(group => group.OrderBy(conversion => conversion.JoinedAt).First())
            .OrderBy(conversion => conversion.JoinedAt)
            .Select(conversion => new[]
            {
                conversion.MemberId.ToString(CultureInfo.InvariantCulture),
                conversion.JoinedAt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                conversion.FullName,
                conversion.Role,
                conversion.Category ?? "",
                conversion.Phone,
                conversion.Email ?? ""
            }));

        return CsvFile(rows, $"hoi-vien-moi-{range.Start:yyyyMMdd}-{range.End:yyyyMMdd}.csv");
    }

    [HttpGet("export/orders")]
    public async Task<IActionResult> ExportOrders(DateTime? startDate, DateTime? endDate)
    {
        var range = ResolveRange(startDate, endDate, TimeHelper.NowVN());
        if (!range.IsValid) return BadRequest(range.Error);

        var orders = await _db.Orders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(order => order.CreatedAt >= range.Start && order.CreatedAt < range.End.AddDays(1))
            .Include(order => order.Member)
            .Include(order => order.Items)
            .OrderBy(order => order.CreatedAt)
            .ToListAsync();

        var rows = new List<string[]>
        {
            new[] { "Mã đơn", "Ngày tạo", "Trạng thái", "Phương thức thanh toán", "Khách hàng", "Sản phẩm", "Tổng tiền (VNĐ)" }
        };
        rows.AddRange(orders.Select(order => new[]
        {
            order.Id.ToString(CultureInfo.InvariantCulture),
            order.CreatedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            GetOrderStatusName(order.Status),
            order.PaymentMethod,
            order.Member?.FullName ?? "Khách lẻ",
            string.Join("; ", order.Items.Select(item => $"{item.ProductName} x{item.Quantity}")),
            order.TotalAmount.ToString("0", CultureInfo.InvariantCulture)
        }));

        return CsvFile(rows, $"don-hang-{range.Start:yyyyMMdd}-{range.End:yyyyMMdd}.csv");
    }

    private async Task<List<MonthlyRevenueRow>> GetMonthlyRevenueAsync(DateTime start, DateTime endExclusive)
    {
        var packageRevenue = await _db.PackagePayments
            .AsNoTracking()
            .Where(payment => payment.Status == PackagePaymentStatus.Confirmed
                && payment.LinkedOrderId == null
                && (payment.ReviewedAt ?? payment.CreatedAt) >= start
                && (payment.ReviewedAt ?? payment.CreatedAt) < endExclusive)
            .GroupBy(payment => new
            {
                Year = (payment.ReviewedAt ?? payment.CreatedAt).Year,
                Month = (payment.ReviewedAt ?? payment.CreatedAt).Month
            })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Amount = group.Sum(payment => payment.Amount)
            })
            .ToListAsync();

        var storeRevenue = await _db.Orders
            .AsNoTracking()
            .Where(order => (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Completed)
                && order.PaidAt >= start && order.PaidAt < endExclusive)
            .GroupBy(order => new { order.PaidAt!.Value.Year, order.PaidAt.Value.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Amount = group.Sum(order => order.TotalAmount)
            })
            .ToListAsync();

        var packageByMonth = packageRevenue.ToDictionary(
            item => new DateTime(item.Year, item.Month, 1), item => item.Amount);
        var storeByMonth = storeRevenue.ToDictionary(
            item => new DateTime(item.Year, item.Month, 1), item => item.Amount);
        var firstMonth = new DateTime(start.Year, start.Month, 1);
        var lastMonth = new DateTime(endExclusive.AddTicks(-1).Year, endExclusive.AddTicks(-1).Month, 1);
        var rows = new List<MonthlyRevenueRow>();
        for (var month = firstMonth; month <= lastMonth; month = month.AddMonths(1))
        {
            rows.Add(new MonthlyRevenueRow
            {
                Month = month,
                PackageRevenue = packageByMonth.TryGetValue(month, out var packageAmount) ? packageAmount : 0m,
                StoreRevenue = storeByMonth.TryGetValue(month, out var storeAmount) ? storeAmount : 0m
            });
        }

        return rows;
    }

    private async Task<List<MemberConversionRow>> GetMemberConversionsAsync(DateTime start, DateTime endExclusive)
    {
        return await (
            from registration in _db.Registrations.AsNoTracking()
            join member in _db.Members.AsNoTracking()
                on registration.ConvertedMemberId equals (int?)member.Id
            let joinedAt = registration.UpdatedAt ?? registration.CreatedAt
            where registration.Status == RegistrationStatus.Joined
                && registration.ConvertedMemberId != null
                && joinedAt >= start && joinedAt < endExclusive
            select new MemberConversionRow
            {
                MemberId = member.Id,
                JoinedAt = joinedAt,
                FullName = member.FullName,
                Role = member.Role,
                Category = member.Category,
                Phone = registration.Phone,
                Email = registration.Email
            })
            .ToListAsync();
    }

    private static DateRange ResolveRange(DateTime? startDate, DateTime? endDate, DateTime now)
    {
        var end = endDate?.Date ?? now.Date;
        var start = startDate?.Date ?? new DateTime(now.Year, now.Month, 1).AddMonths(-11);
        if (start > end)
            return new DateRange(start, end, false, "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        if (end > now.Date.AddYears(MaximumRangeYears) || start < end.AddYears(-MaximumRangeYears))
            return new DateRange(start, end, false, $"Khoảng ngày không được vượt quá {MaximumRangeYears} năm.");
        return new DateRange(start, end, true, null);
    }

    private static string GetOrderStatusName(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "Chờ xử lý",
        OrderStatus.Paid => "Đã thanh toán",
        OrderStatus.Completed => "Hoàn thành",
        OrderStatus.Cancelled => "Đã hủy",
        _ => status.ToString()
    };

    private static FileContentResult CsvFile(IEnumerable<string[]> rows, string fileName)
    {
        var content = string.Join("\r\n", rows.Select(row => string.Join(",", row.Select(EscapeCsv)))) + "\r\n";
        var body = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(content)).ToArray();
        return new FileContentResult(body, "text/csv; charset=utf-8") { FileDownloadName = fileName };
    }

    private static string EscapeCsv(string? value)
    {
        value ??= "";
        var firstNonWhitespace = value.TrimStart(' ', '\t', '\r', '\n');
        if (firstNonWhitespace.Length > 0 && "=+-@".Contains(firstNonWhitespace[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private sealed record DateRange(DateTime Start, DateTime End, bool IsValid, string? Error);

    private sealed class MonthlyRevenueRow
    {
        public DateTime Month { get; set; }
        public decimal PackageRevenue { get; set; }
        public decimal StoreRevenue { get; set; }
    }

    private sealed class ProductSalesRow
    {
        public string Name { get; set; } = "";
        public int Quantity { get; set; }
        public decimal Revenue { get; set; }
    }

    private sealed class MemberConversionRow
    {
        public int MemberId { get; set; }
        public DateTime JoinedAt { get; set; }
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public string? Category { get; set; }
        public string Phone { get; set; } = "";
        public string? Email { get; set; }
    }
}

public sealed class RequireAnyReportsPermissionAttribute : TypeFilterAttribute
{
    public RequireAnyReportsPermissionAttribute() : base(typeof(ReportsPermissionFilter)) { }
}

public sealed class ReportsPermissionFilter : IAsyncAuthorizationFilter
{
    private readonly IRolePermissionService _permissions;

    public ReportsPermissionFilter(IRolePermissionService permissions) => _permissions = permissions;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        var cancellationToken = context.HttpContext.RequestAborted;
        if (await _permissions.HasPermissionAsync(user, "dashboard", cancellationToken)
            || await _permissions.HasPermissionAsync(user, "training-management", cancellationToken))
            return;

        context.Result = new ForbidResult();
    }
}

public sealed class AdminReportsViewModel
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public List<string> RevenueLabels { get; set; } = new();
    public List<decimal> PackageRevenue { get; set; } = new();
    public List<decimal> StoreRevenue { get; set; } = new();
    public List<string> ProductNames { get; set; } = new();
    public List<int> ProductQuantities { get; set; } = new();
    public List<decimal> ProductRevenues { get; set; } = new();
    public int RenewalCount { get; set; }
    public int NonRenewalCount { get; set; }
    public int EndingSubscriptionCount { get; set; }
    public List<string> AttendanceLabels { get; set; } = new();
    public List<int> AttendanceValues { get; set; } = new();
    public int AttendanceLast7Days { get; set; }
    public int AttendanceLast30Days { get; set; }
    public List<string> NewMemberLabels { get; set; } = new();
    public List<int> NewMemberCounts { get; set; } = new();
}
