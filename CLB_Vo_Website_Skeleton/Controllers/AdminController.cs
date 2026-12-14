using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("dashboard")]
[Route("admin")]
public class AdminController : Controller
{
    private readonly AppDbContext _db;

    public AdminController(AppDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var now = TimeHelper.NowVN();
        var startOfMonth = new DateTime(now.Year, now.Month, 1);
        var next7Days = now.Date.AddDays(7);

        // 1. Thống kê số lượng (chỉ đọc → AsNoTracking, đợt FINAL/giai đoạn 7)
        var totalMembers = await _db.Members.AsNoTracking().CountAsync(m => m.Category != "HLV" && m.Category != "Trợ giảng");
        var activeMembers = await _db.MemberSubscriptions.AsNoTracking()
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate >= now.Date)
            .Select(s => s.MemberId)
            .Distinct()
            .CountAsync();

        var expiringSubs = await _db.MemberSubscriptions.AsNoTracking()
            .Include(s => s.Member)
            .Include(s => s.Package)
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate >= now.Date && s.EndDate <= next7Days)
            .OrderBy(s => s.EndDate)
            .ToListAsync();

        var pendingRegs = await _db.Registrations.AsNoTracking().CountAsync(r => r.Status == RegistrationStatus.New);
        var pendingOrders = await _db.Orders.AsNoTracking().CountAsync(o => o.Status == OrderStatus.Pending);
        var sessionsThisMonth = await _db.AttendanceRecords.AsNoTracking().CountAsync(a => a.CheckInTime.Month == now.Month && a.CheckInTime.Year == now.Year);

        // 2. Tính doanh thu (Từ Đơn hàng đã thanh toán/hoàn thành + Gói tập đã bán)
        // Doanh thu Đơn hàng
        var orderRevenue = await _db.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.Paid || o.Status == OrderStatus.Completed)
            .SumAsync(o => o.TotalAmount);

        // Package receipts linked to a store order are represented by that order to avoid counting them twice.
        var subRevenue = await _db.PackagePayments.AsNoTracking()
            .Where(payment => payment.Status == PackagePaymentStatus.Confirmed && payment.LinkedOrderId == null)
            .SumAsync(payment => payment.Amount);

        var totalRevenue = orderRevenue + subRevenue;

        var revenueThisMonth = await _db.Orders.AsNoTracking()
            .Where(o => (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Completed) && o.PaidAt >= startOfMonth)
            .SumAsync(o => o.TotalAmount)
            + await _db.PackagePayments.AsNoTracking()
                .Where(payment => payment.Status == PackagePaymentStatus.Confirmed && payment.LinkedOrderId == null
                    && (payment.ReviewedAt ?? payment.CreatedAt) >= startOfMonth)
                .SumAsync(payment => payment.Amount);

        // 3. Dữ liệu biểu đồ 6 tháng gần nhất
        var sixMonthsAgo = startOfMonth.AddMonths(-5);
        var months = new List<string>();
        var revenues = new List<decimal>();

        for (int i = 0; i < 6; i++)
        {
            var monthStart = sixMonthsAgo.AddMonths(i);
            months.Add($"T{monthStart.Month}");

            var mOrderRev = await _db.Orders.AsNoTracking()
                .Where(o => (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Completed)
                         && o.PaidAt >= monthStart && o.PaidAt < monthStart.AddMonths(1))
                .SumAsync(o => o.TotalAmount);

            var mSubRev = await _db.PackagePayments.AsNoTracking()
                .Where(payment => payment.Status == PackagePaymentStatus.Confirmed && payment.LinkedOrderId == null
                    && (payment.ReviewedAt ?? payment.CreatedAt) >= monthStart
                    && (payment.ReviewedAt ?? payment.CreatedAt) < monthStart.AddMonths(1))
                .SumAsync(payment => payment.Amount);

            revenues.Add(mOrderRev + mSubRev);
        }

        // 4. Đổ vào ViewModel
        var vm = new AdminDashboardViewModel
        {
            TotalMembers = totalMembers,
            ActiveMembers = activeMembers,
            ExpiringSubscriptionsCount = expiringSubs.Count,
            PendingRegistrationsCount = pendingRegs,
            PendingOrdersCount = pendingOrders,
            TotalSessionsThisMonth = sessionsThisMonth,
            
            TotalRevenue = totalRevenue,
            RevenueThisMonth = revenueThisMonth,

            ExpiringSubscriptions = expiringSubs.Take(5).ToList(),
            
            RecentRegistrations = await _db.Registrations.AsNoTracking().OrderByDescending(r => r.CreatedAt).Take(5).ToListAsync(),
            RecentOrders = await _db.Orders.AsNoTracking().IgnoreQueryFilters().Include(o => o.Member)
                .OrderByDescending(o => o.CreatedAt).Take(5).ToListAsync(),

            ChartMonths = months,
            ChartRevenues = revenues,

            AdminName = User.Identity?.Name?.Split('@')[0] ?? "Admin",
            CurrentDate = TimeHelper.NowVN().ToString("dddd, dd/MM/yyyy", new System.Globalization.CultureInfo("vi-VN"))
        };

        return View(vm);
    }
}
