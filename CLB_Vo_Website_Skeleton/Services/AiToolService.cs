using System.Globalization;
using System.Text;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

/// <summary>
/// Các "công cụ" truy vấn dữ liệu nội bộ cho AI (Phần 6 yêu cầu).
/// Mỗi phương thức chỉ trả về dữ liệu thuộc đúng phạm vi quyền của người dùng:
/// - Member: chỉ dữ liệu của chính MemberId lấy từ phiên đăng nhập phía server.
/// - Staff: chỉ dữ liệu do chính Staff tạo (CreatedByUserId), trừ danh mục công khai.
/// - Admin: toàn CLB (giữ nguyên ngữ nghĩa AdminAiService hiện tại).
/// Không có API nào nhận MemberId/UserId từ client và không có truy vấn SQL tự do.
/// </summary>
public sealed class AiToolService : IAiToolService
{
    private readonly AppDbContext _db;
    private readonly IRolePermissionService _rolePermissions;

    public AiToolService(AppDbContext db, IRolePermissionService rolePermissions)
    {
        _db = db;
        _rolePermissions = rolePermissions;
    }

    private static string N0(decimal value) => value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));

    /// <summary>Ngày bắt đầu/tháng hiện tại theo giờ VN (TimeHelper.NowVN).</summary>
    private static (DateTime Now, DateTime MonthStart, DateTime NextMonthStart, DateTime WeekStart) Periods()
    {
        var now = TimeHelper.NowVN();
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var diff = ((int)now.DayOfWeek + 6) % 7; // Thứ Hai = 0
        var weekStart = now.Date.AddDays(-diff);
        return (now, monthStart, monthStart.AddMonths(1), weekStart);
    }

    private static string D(DateTime value) => value.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("vi-VN"));

    private static string StatusText(SubscriptionStatus status) => status switch
    {
        SubscriptionStatus.Active => "Đang hoạt động",
        SubscriptionStatus.Expired => "Đã hết hạn",
        SubscriptionStatus.Paused => "Tạm dừng",
        SubscriptionStatus.Cancelled => "Đã hủy",
        _ => status.ToString()
    };

    // =====================================================
    // MEMBER TOOL — chỉ dữ liệu của chính hội viên đăng nhập
    // =====================================================

    /// <summary>Gói tập hiện tại của Member đang đăng nhập. MemberId bắt buộc từ server context.</summary>
    public async Task<string> GetMySubscriptionAsync(int memberId, CancellationToken cancellationToken = default)
    {
        var now = TimeHelper.NowVN();
        var subs = await _db.MemberSubscriptions
            .AsNoTracking()
            .Where(s => s.MemberId == memberId)
            .OrderByDescending(s => s.StartDate)
            .Take(5)
            .ToListAsync(cancellationToken);

        if (subs.Count == 0)
            return "Hội viên hiện chưa có gói tập nào trong hệ thống.";

        var sb = new StringBuilder();
        foreach (var s in subs)
        {
            var packageName = await _db.TrainingPackages.AsNoTracking()
                .Where(p => p.Id == s.PackageId).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
            var daysLeft = (s.EndDate.Date - now.Date).Days;
            sb.AppendLine(
                $"- Gói \"{packageName ?? "không rõ tên"}\": {StatusText(s.Status)}, " +
                $"từ {D(s.StartDate)} đến {D(s.EndDate)}, tổng {s.TotalSessions} buổi, còn lại {s.RemainingSessions} buổi" +
                (s.Status == SubscriptionStatus.Active ? $", còn {daysLeft} ngày" : "") + ".");
        }
        if (subs.Any(s => s.Status == SubscriptionStatus.Active && (s.EndDate.Date - now.Date).Days <= 7))
            sb.AppendLine("Lưu ý: gói đang hoạt động sắp hết hạn (trong 7 ngày) — nên gia hạn sớm tại Member Portal.");
        return sb.ToString().Trim();
    }

    /// <summary>Lịch sử điểm danh gần đây của chính Member.</summary>
    public async Task<string> GetMyAttendanceAsync(int memberId, int take = 10, CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 50);
        var (now, monthStart, nextMonthStart, _) = Periods();

        var thisMonth = await _db.AttendanceRecords.AsNoTracking()
            .CountAsync(a => a.MemberId == memberId && a.CheckInTime >= monthStart && a.CheckInTime < nextMonthStart, cancellationToken);
        var recent = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.MemberId == memberId)
            .OrderByDescending(a => a.CheckInTime)
            .Take(take)
            .ToListAsync(cancellationToken);

        if (recent.Count == 0)
            return "Hội viên chưa có lịch sử điểm danh nào.";

        var sb = new StringBuilder();
        sb.AppendLine($"Số buổi điểm danh trong tháng này: {thisMonth}.");
        sb.AppendLine("Các lần điểm danh gần nhất:");
        foreach (var r in recent)
            sb.AppendLine($"- {r.CheckInTime:dd/MM/yyyy HH:mm}" + (string.IsNullOrWhiteSpace(r.Note) ? "" : $" ({r.Note.Trim()})"));
        _ = now;
        return sb.ToString().Trim();
    }

    /// <summary>Đơn đăng ký tập thử/đăng ký lớp của chính hội viên (theo số điện thoại hồ sơ nếu có) và lượt đặt lớp.</summary>
    public async Task<string> GetMyBookingsAsync(int memberId, CancellationToken cancellationToken = default)
    {
        var member = await _db.Members.AsNoTracking()
            .Where(m => m.Id == memberId)
            .Select(m => new { m.Phone })
            .FirstOrDefaultAsync(cancellationToken);

        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(member?.Phone))
        {
            var regs = await _db.Registrations.AsNoTracking()
                .Where(r => r.Phone == member.Phone)
                .OrderByDescending(r => r.CreatedAt)
                .Take(5)
                .ToListAsync(cancellationToken);
            if (regs.Count > 0)
            {
                sb.AppendLine("Đơn đăng ký liên quan đến số điện thoại của hội viên:");
                foreach (var r in regs)
                    sb.AppendLine($"- Mã {r.RegistrationCode}: trạng thái {r.Status}, ngày đăng ký {D(r.CreatedAt)}" +
                        (r.TrialDate.HasValue ? $", lịch tập thử {D(r.TrialDate.Value)}" : "") + ".");
            }
        }

        var bookings = await _db.ClassBookings.AsNoTracking()
            .Where(b => b.MemberId == memberId)
            .OrderByDescending(b => b.BookingDate)
            .Take(10)
            .ToListAsync(cancellationToken);
        if (bookings.Count > 0)
        {
            sb.AppendLine("Các lượt đặt lớp gần đây:");
            foreach (var b in bookings)
                sb.AppendLine($"- Ngày {D(b.BookingDate)}: trạng thái {b.Status}.");
        }

        return sb.Length == 0
            ? "Hội viên chưa có đơn đăng ký tập thử hoặc lượt đặt lớp nào."
            : sb.ToString().Trim();
    }

    /// <summary>Giải thích trạng thái gói tập (không cần DB).</summary>
    public static string ExplainSubscriptionStatus() =>
        "Trạng thái gói tập: Đang hoạt động (Active) = còn hiệu lực và còn buổi; " +
        "Đã hết hạn (Expired) = qua ngày kết thúc hoặc hết buổi; " +
        "Tạm dừng (Paused) = đang tạm ngưng theo yêu cầu đã duyệt; Đã hủy (Cancelled) = đã hủy.";

    // =====================================================
    // PUBLIC TOOL — dữ liệu công khai đã có trong AiChatService
    // =====================================================

    /// <summary>Danh mục nguồn chính thức cho khách: gói tập, lịch tập, khung giờ, sản phẩm, sự kiện sắp tới.</summary>
    public async Task<string> GetPublicCatalogAsync(CancellationToken cancellationToken = default)
    {
        var packages = await _db.TrainingPackages.AsNoTracking()
            .Where(p => p.IsActive).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Take(20)
            .ToListAsync(cancellationToken);
        var schedules = await _db.ClassSchedules.AsNoTracking()
            .Where(s => s.IsActive).OrderBy(s => (int)s.DayOfWeek).Take(50)
            .ToListAsync(cancellationToken);
        schedules = schedules.OrderBy(s => (int)s.DayOfWeek).ThenBy(s => s.StartTime).ToList();
        var events = await _db.Events.AsNoTracking()
            .Where(e => e.EventDate >= DateTime.Today).OrderBy(e => e.EventDate).Take(10)
            .ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("GÓI TẬP ĐANG MỞ:");
        foreach (var p in packages)
            sb.AppendLine($"- {p.Name}: {p.PricePerMonth:N0} đ/tháng" +
                (string.IsNullOrWhiteSpace(p.SessionsPerWeek) ? "" : $", {p.SessionsPerWeek}") +
                (string.IsNullOrWhiteSpace(p.Benefits) ? "" : $" — {p.Benefits!.Trim()}"));
        if (packages.Count == 0) sb.AppendLine("(Chưa có dữ liệu gói tập.)");

        sb.AppendLine("LỊCH TẬP HÀNG TUẦN:");
        foreach (var s in schedules)
            sb.AppendLine($"- Thứ {s.DayOfWeek}: {s.StartTime:hh\\:mm}–{s.EndTime:hh\\:mm} — {s.Name}" +
                (string.IsNullOrWhiteSpace(s.CoachName) ? "" : $" (HLV {s.CoachName})"));
        if (schedules.Count == 0) sb.AppendLine("(Chưa có lịch tập trong hệ thống.)");

        if (events.Count > 0)
        {
            sb.AppendLine("SỰ KIỆN SẮP TỚI:");
            foreach (var e in events)
                sb.AppendLine($"- {e.Title}: {e.EventDate:dd/MM/yyyy} tại {e.Location}.");
        }
        return sb.ToString().Trim();
    }

    // =====================================================
    // ADMIN/STAF TOOL — giữ ngữ nghĩa AdminAiService (có kiểm quyền)
    // =====================================================

    /// <summary>Doanh thu theo khoảng ngày. Chỉ Admin toàn CLB; Staff chỉ đơn do mình tạo (nếu được phép xem thu).</summary>
    public async Task<string> GetRevenueStatisticsAsync(AiScope scope, string? staffUserId, DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        var income = await GetIncomeSumAsync(scope, staffUserId, from, to, cancellationToken);
        var count = scope == AiScope.Staff
            ? await _db.Orders.AsNoTracking().CountAsync(o => o.CreatedByUserId == staffUserId && IsPaid(o.Status) && o.PaidAt >= from && o.PaidAt < to, cancellationToken)
            : await _db.Orders.AsNoTracking().CountAsync(o => IsPaid(o.Status) && o.PaidAt >= from && o.PaidAt < to, cancellationToken);
        return $"{N0(income)} VND từ {D(from)} đến {D(to.Date.AddDays(-1))} ({count} đơn đã thanh toán).";
    }

    private static bool IsPaid(OrderStatus status) => status is OrderStatus.Paid or OrderStatus.Completed;

    /// <summary>
    /// Tổng thu nhập (chuẩn thống nhất toàn hệ thống): đơn Paid/Completed theo PaidAt +
    /// PackagePayments Confirmed chưa gắn đơn theo (ReviewedAt ?? CreatedAt).
    /// Dùng fallback CreatedAt để tiền gói đã xác nhận nhưng thiếu ReviewedAt (dữ liệu cũ/sửa tay)
    /// không bị lọt khỏi báo cáo — khớp với AdminController/AdminReportsController.
    /// </summary>
    private async Task<decimal> GetIncomeSumAsync(AiScope scope, string? staffUserId, DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        var orders = _db.Orders.AsNoTracking();
        var orderSum = scope == AiScope.Staff
            ? await orders.Where(o => o.CreatedByUserId == staffUserId && IsPaid(o.Status) && o.PaidAt >= from && o.PaidAt < to)
                .SumAsync(o => (decimal?)o.TotalAmount, cancellationToken) ?? 0m
            : await orders.Where(o => IsPaid(o.Status) && o.PaidAt >= from && o.PaidAt < to)
                .SumAsync(o => (decimal?)o.TotalAmount, cancellationToken) ?? 0m;

        if (scope == AiScope.Staff) return orderSum; // Staff không xem thanh toán gói của người khác.

        var packages = await _db.PackagePayments.AsNoTracking()
            .Where(p => p.Status == PackagePaymentStatus.Confirmed && p.LinkedOrderId == null
                && (p.ReviewedAt ?? p.CreatedAt) >= from && (p.ReviewedAt ?? p.CreatedAt) < to)
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;
        return orderSum + packages;
    }

    /// <summary>Thống kê hội viên toàn CLB — chỉ Admin.</summary>
    public async Task<string> GetMemberStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var (now, monthStart, nextMonthStart, _) = Periods();
        _ = now;
        var total = await _db.Members.AsNoTracking()
            .CountAsync(m => m.Category != "HLV" && m.Category != "Trợ giảng" && !m.IsDeleted, cancellationToken);
        var active = await _db.Members.AsNoTracking()
            .Where(m => m.Category != "HLV" && m.Category != "Trợ giảng" && !m.IsDeleted &&
                _db.MemberSubscriptions.Any(s => s.MemberId == m.Id && s.Status == SubscriptionStatus.Active && s.EndDate >= DateTime.Today))
            .CountAsync(cancellationToken);
        var newThisMonth = await _db.Members.AsNoTracking()
            .CountAsync(m => m.Category != "HLV" && m.Category != "Trợ giảng" && !m.IsDeleted &&
                m.JoinDate >= monthStart && m.JoinDate < nextMonthStart, cancellationToken);
        var inactive30 = await CountInactiveMembersAsync(30, cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"Tổng hội viên (loại HLV/Trợ giảng): {total}.");
        sb.AppendLine($"Hội viên đang hoạt động (gói Active còn hạn): {active}.");
        sb.AppendLine($"Hội viên mới theo JoinDate trong tháng: {newThisMonth}.");
        sb.AppendLine($"Hội viên không điểm danh trong 30 ngày gần nhất: {inactive30} (chưa tự động đổi trạng thái).");
        return sb.ToString().Trim();
    }

    private async Task<int> CountInactiveMembersAsync(int days, CancellationToken cancellationToken)
    {
        var cutoff = TimeHelper.NowVN().AddDays(-days);
        return await _db.Members.AsNoTracking()
            .Where(m => m.Category != "HLV" && m.Category != "Trợ giảng" && !m.IsDeleted &&
                _db.MemberSubscriptions.Any(s => s.MemberId == m.Id && s.Status == SubscriptionStatus.Active && s.EndDate >= DateTime.Today) &&
                !_db.AttendanceRecords.Any(a => a.MemberId == m.Id && a.CheckInTime >= cutoff))
            .CountAsync(cancellationToken);
    }

    /// <summary>Gói sắp hết hạn trong N ngày — chỉ Admin (toàn CLB). Staff bị chặn ở tầng gọi.</summary>
    public async Task<string> GetExpiringSubscriptionsAsync(int withinDays = 7, CancellationToken cancellationToken = default)
    {
        withinDays = Math.Clamp(withinDays, 1, 90);
        var today = DateTime.Today;
        var until = today.AddDays(withinDays);
        var rows = await _db.MemberSubscriptions.AsNoTracking()
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate >= today && s.EndDate <= until)
            .OrderBy(s => s.EndDate).Take(20).ToListAsync(cancellationToken);
        if (rows.Count == 0) return $"Không có gói nào sắp hết hạn trong {withinDays} ngày tới.";

        var memberNames = await _db.Members.AsNoTracking()
            .Where(m => rows.Select(r => r.MemberId).Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.FullName, cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"Gói sắp hết hạn trong {withinDays} ngày ({rows.Count} gói đầu):");
        foreach (var r in rows)
            sb.AppendLine($"- {memberNames.GetValueOrDefault(r.MemberId, "?")}: hết hạn {D(r.EndDate)}, còn {r.RemainingSessions} buổi.");
        return sb.ToString().Trim();
    }

    /// <summary>Gói đang hoạt động — chỉ Admin.</summary>
    public async Task<string> GetActiveSubscriptionsAsync(CancellationToken cancellationToken = default)
    {
        var today = DateTime.Today;
        var active = await _db.MemberSubscriptions.AsNoTracking()
            .CountAsync(s => s.Status == SubscriptionStatus.Active && s.EndDate >= today, cancellationToken);
        var paused = await _db.MemberSubscriptions.AsNoTracking()
            .CountAsync(s => s.Status == SubscriptionStatus.Paused, cancellationToken);
        var distinctMembers = await _db.MemberSubscriptions.AsNoTracking()
            .Where(s => s.Status == SubscriptionStatus.Active && s.EndDate >= today)
            .Select(s => s.MemberId).Distinct().CountAsync(cancellationToken);
        return $"Gói đang hoạt động: {active} ({distinctMembers} hội viên); tạm dừng: {paused}.";
    }

    /// <summary>Tổng quan Admin cho dashboard/tổng hợp nhanh.</summary>
    public async Task<string> GetClubOverviewAsync(CancellationToken cancellationToken = default)
    {
        var (now, monthStart, nextMonthStart, _) = Periods();
        var revenueMonth = await GetIncomeSumAsync(AiScope.Admin, null, monthStart, nextMonthStart, cancellationToken);
        var memberStats = await GetMemberStatisticsAsync(cancellationToken);
        var activeSubs = await GetActiveSubscriptionsAsync(cancellationToken);
        var pendingRegs = await GetPendingRegistrationsAsync(cancellationToken);
        var inventory = await GetInventoryStatisticsAsync(cancellationToken);
        var events = await GetUpcomingEventsAsync(cancellationToken);
        var todayIncome = await GetIncomeSumAsync(AiScope.Admin, null, now.Date, now.Date.AddDays(1), cancellationToken);
        var authority = "";
        _ = authority;
        return $"Hôm nay: {D(now)}.\nDoanh thu hôm nay (ước theo dữ liệu đã ghi): {N0(todayIncome)} VND.\n" +
               $"Doanh thu tháng này: {N0(revenueMonth)} VND.\n{memberStats}\n{activeSubs}\n{pendingRegs}\n{inventory}\n{events}";
    }

    /// <summary>Thu/chi tài chính tháng hiện tại (Admin) — chi chỉ tính khoản đã duyệt, không tự suy lợi nhuận ngoài số liệu này.</summary>
    public async Task<string> GetFinancialSummaryAsync(CancellationToken cancellationToken = default)
    {
        var (_, monthStart, nextMonthStart, _) = Periods();
        var income = await GetIncomeSumAsync(AiScope.Admin, null, monthStart, nextMonthStart, cancellationToken);
        var approvedExpense = await _db.FinancialEntries.AsNoTracking()
            .Where(e => e.Type == FinancialEntryType.Expense && e.Status == FinancialEntryStatus.Approved &&
                        e.OccurredAt >= monthStart && e.OccurredAt < nextMonthStart)
            .SumAsync(e => (decimal?)e.Amount, cancellationToken) ?? 0m;
        var pendingExpense = await _db.FinancialEntries.AsNoTracking()
            .Where(e => e.Type == FinancialEntryType.Expense && e.Status == FinancialEntryStatus.Pending)
            .SumAsync(e => (decimal?)e.Amount, cancellationToken) ?? 0m;
        var byCategory = await _db.FinancialEntries.AsNoTracking()
            .Where(e => e.Type == FinancialEntryType.Expense && e.Status == FinancialEntryStatus.Approved &&
                        e.OccurredAt >= monthStart && e.OccurredAt < nextMonthStart)
            .GroupBy(e => e.Category)
            .Select(g => new { Category = g.Key, Amount = g.Sum(e => e.Amount) })
            .OrderByDescending(g => g.Amount).Take(5).ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine($"Tháng này: thu {N0(income)} VND; chi đã duyệt {N0(approvedExpense)} VND; chênh lệch thu−chi đã duyệt {N0(income - approvedExpense)} VND (chỉ theo dữ liệu kế toán hiện có).");
        sb.AppendLine($"Chi đang chờ duyệt (toàn thời gian): {N0(pendingExpense)} VND.");
        if (byCategory.Count > 0)
        {
            sb.AppendLine("Chi đã duyệt theo nhóm:");
            foreach (var c in byCategory) sb.AppendLine($"- {c.Category}: {N0(c.Amount)} VND.");
        }
        return sb.ToString().Trim();
    }

    /// <summary>Điểm danh toàn CLB tháng này — Admin; Staff chỉ lượt do mình ghi nếu có CreatedBy (bảng hiện không có cột này nên Staff nhận tổng lượt điểm danh tháng dạng ẩn danh là không phù hợp → chặn).</summary>
    public async Task<string> GetAttendanceStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var (_, monthStart, nextMonthStart, _) = Periods();
        var sessions = await _db.AttendanceRecords.AsNoTracking()
            .CountAsync(a => a.CheckInTime >= monthStart && a.CheckInTime < nextMonthStart, cancellationToken);
        var distinct = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.CheckInTime >= monthStart && a.CheckInTime < nextMonthStart)
            .Select(a => a.MemberId).Distinct().CountAsync(cancellationToken);
        return $"Lượt điểm danh tháng này: {sessions} buổi của {distinct} hội viên.";
    }

    /// <summary>Đăng ký chờ duyệt — Admin toàn CLB; Staff theo giới hạn ở AdminAiAssistant (đăng ký mới).</summary>
    public async Task<string> GetPendingRegistrationsAsync(CancellationToken cancellationToken = default)
    {
        var pending = await _db.Registrations.AsNoTracking()
            .CountAsync(r => r.Status == RegistrationStatus.New, cancellationToken);
        var pendingOrders = await _db.Orders.AsNoTracking()
            .CountAsync(o => o.Status == OrderStatus.Pending, cancellationToken);
        return $"Đăng ký mới đang chờ xử lý: {pending}; đơn hàng chờ xử lý: {pendingOrders}.";
    }

    /// <summary>Tồn kho — Admin toàn CLB; Staff chỉ khi có quyền inventory (kiểm ở tầng gọi).</summary>
    public async Task<string> GetInventoryStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var total = await _db.Products.AsNoTracking()
            .Where(p => p.IsActive && !p.IsDeleted).SumAsync(p => (long?)p.Stock, cancellationToken) ?? 0L;
        var low = await _db.Products.AsNoTracking()
            .Where(p => p.IsActive && !p.IsDeleted && p.Stock <= p.MinimumStock)
            .OrderBy(p => p.Stock).Take(20).ToListAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"Tổng tồn kho: {total} đơn vị.");
        if (low.Count == 0) sb.AppendLine("Không có mặt hàng sắp hết kho."); else
        {
            sb.AppendLine("Mặt hàng sắp hết kho:");
            foreach (var p in low) sb.AppendLine($"- {p.Name}: còn {p.Stock} (mức tối thiểu {p.MinimumStock}).");
        }
        return sb.ToString().Trim();
    }

    /// <summary>Sản phẩm bán chạy tháng này — chỉ Admin.</summary>
    public async Task<string> GetBestSellersAsync(CancellationToken cancellationToken = default)
    {
        var (_, monthStart, nextMonthStart, _) = Periods();
        var rows = await _db.OrderItems.AsNoTracking()
            .Join(_db.Orders.AsNoTracking(), i => i.OrderId, o => o.Id, (i, o) => new { i.ProductName, i.Quantity, o.Status, o.PaidAt })
            .Where(x => IsPaid(x.Status) && x.PaidAt >= monthStart && x.PaidAt < nextMonthStart)
            .GroupBy(x => x.ProductName)
            .Select(g => new { Name = g.Key, Qty = g.Sum(x => x.Quantity) })
            .OrderByDescending(g => g.Qty).Take(5).ToListAsync(cancellationToken);
        if (rows.Count == 0) return "Tháng này chưa có sản phẩm bán chạy được ghi nhận.";
        var sb = new StringBuilder();
        sb.AppendLine("Sản phẩm bán chạy tháng này:");
        foreach (var r in rows) sb.AppendLine($"- {r.Name}: {r.Qty} sản phẩm.");
        return sb.ToString().Trim();
    }

    /// <summary>Sự kiện sắp tới (công khai) — mọi phạm vi đều dùng được.</summary>
    public async Task<string> GetUpcomingEventsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _db.Events.AsNoTracking()
            .Where(e => e.EventDate >= DateTime.Today).OrderBy(e => e.EventDate).Take(10).ToListAsync(cancellationToken);
        if (rows.Count == 0) return "Hiện chưa có sự kiện sắp tới.";
        var sb = new StringBuilder();
        sb.AppendLine("Sự kiện sắp tới:");
        foreach (var e in rows) sb.AppendLine($"- {e.Title}: {e.EventDate:dd/MM/yyyy} tại {e.Location}.");
        return sb.ToString().Trim();
    }

    /// <summary>Dữ liệu riêng của Staff (chỉ do chính Staff tạo) — giữ ngữ nghĩa AskStaffAsync hiện tại.</summary>
    public async Task<string> GetStaffOwnSummaryAsync(string staffUserId, CancellationToken cancellationToken = default)
    {
        var orders = await _db.Orders.AsNoTracking()
            .Where(o => o.CreatedByUserId == staffUserId).ToListAsync(cancellationToken);
        var entries = await _db.FinancialEntries.AsNoTracking()
            .Where(e => e.CreatedByUserId == staffUserId && e.Type == FinancialEntryType.Expense)
            .Take(500).ToListAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine("DỮ LIỆU RIÊNG CỦA STAFF:");
        sb.AppendLine($"Số đơn do bạn tạo: {orders.Count}; đã thanh toán/hoàn tất: {orders.Count(o => IsPaid(o.Status))}.");
        sb.AppendLine($"Đề xuất chi của bạn: {entries.Count} (chờ duyệt {N0(entries.Where(e => e.Status == FinancialEntryStatus.Pending).Sum(e => e.Amount))} VND, đã duyệt {N0(entries.Where(e => e.Status == FinancialEntryStatus.Approved).Sum(e => e.Amount))} VND).");
        return sb.ToString().Trim();
    }

    /// <summary>Kiểm quyền Staff xem tồn kho (theo catalog).</summary>
    public async Task<bool> StaffCanSeeInventoryAsync(System.Security.Claims.ClaimsPrincipal user, CancellationToken cancellationToken = default) =>
        await _rolePermissions.HasPermissionAsync(user, "inventory-management", cancellationToken);

    // =====================================================
    // HLV (Coach) TOOL — chỉ dữ liệu thuộc lớp được phân công cho chính HLV.
    // UserId luôn từ server context; mọi truy vấn đều lọc theo CoachUserId
    // (kèm CoachName legacy qua danh sách tên đã giải quyết ở tầng gọi).
    // =====================================================

    private async Task<(List<int> ClassIds, string CoachName)> ResolveCoachClassesAsync(string coachUserId, CancellationToken cancellationToken)
    {
        // AUD-05: sở hữu lớp chỉ theo CoachUserId (server). CoachName chỉ để hiển thị.
        var coachName = await _db.Members.AsNoTracking()
            .Where(m => m.UserId == coachUserId)
            .Select(m => m.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? "";
        var ids = await _db.ClassSchedules.AsNoTracking()
            .Where(s => s.CoachUserId == coachUserId)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);
        return (ids, coachName);
    }

    private static string DayLabelVung(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "Thứ 2", DayOfWeek.Tuesday => "Thứ 3", DayOfWeek.Wednesday => "Thứ 4",
        DayOfWeek.Thursday => "Thứ 5", DayOfWeek.Friday => "Thứ 6", DayOfWeek.Saturday => "Thứ 7",
        _ => "Chủ nhật"
    };

    /// <summary>Danh sách lớp HLV phụ trách (mã lớp, bộ môn, lịch, sĩ số hiện tại/tối đa).</summary>
    public async Task<string> GetMyClassesAsync(string coachUserId, CancellationToken cancellationToken = default)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        if (ids.Count == 0) return "Bạn hiện chưa được phân công phụ trách lớp nào.";
        var rawClasses = await _db.ClassSchedules.AsNoTracking()
            .Include(s => s.ClubLocation)
            .Where(s => ids.Contains(s.Id))
            .ToListAsync(cancellationToken);
        // Sắp xếp trong bộ nhớ: TimeSpan không ORDER BY được ở tầng DB (SQLite trong test).
        var classes = rawClasses.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"Bạn đang phụ trách {classes.Count} lớp:");
        foreach (var c in classes)
        {
            var enrolled = await _db.ClassEnrollments.CountAsync(e => e.ClassId == c.Id && e.Status == "Active", cancellationToken);
            sb.AppendLine($"- [{c.ClassCode ?? ("Lớp #" + c.Id)}] {c.Name} ({c.Discipline ?? "chưa ghi bộ môn"}) — {DayLabelVung(c.DayOfWeek)} {c.StartTime:hh\\:mm}–{c.EndTime:hh\\:mm}" +
                (c.ClubLocation != null ? $" tại {c.ClubLocation.Name}" : "") +
                $"; sĩ số {enrolled}" + (c.Capacity.HasValue ? $"/{c.Capacity.Value}" : "") +
                $"; trạng thái {(c.IsActive ? "đang hoạt động" : "đã dừng")} ({c.Status}).");
        }
        return sb.ToString().Trim();
    }

    /// <summary>Thống kê lớp của HLV: số lớp, tổng võ sinh (không trùng), sĩ số từng lớp.</summary>
    public async Task<string> GetMyClassStatisticsAsync(string coachUserId, CancellationToken cancellationToken = default)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        if (ids.Count == 0) return "Bạn hiện chưa được phân công phụ trách lớp nào.";
        var enrollments = await _db.ClassEnrollments.AsNoTracking()
            .Where(e => ids.Contains(e.ClassId) && e.Status == "Active")
            .ToListAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"Số lớp phụ trách: {ids.Count}.");
        sb.AppendLine($"Tổng lượt xếp lớp: {enrollments.Count}; võ sinh khác nhau: {enrollments.Select(e => e.MemberId).Distinct().Count()}.");
        foreach (var g in enrollments.GroupBy(e => e.ClassId).OrderBy(g => g.Key))
        {
            var cls = await _db.ClassSchedules.AsNoTracking().Where(s => s.Id == g.Key).Select(s => new { s.ClassCode, s.Name }).FirstOrDefaultAsync(cancellationToken);
            sb.AppendLine($"- Lớp [{cls?.ClassCode ?? ("#" + g.Key)}] {cls?.Name}: {g.Count()} võ sinh.");
        }
        return sb.ToString().Trim();
    }

    /// <summary>Lịch dạy của HLV: hôm nay + cả tuần (theo DayOfWeek của lịch lớp).</summary>
    public async Task<string> GetMyScheduleAsync(string coachUserId, CancellationToken cancellationToken = default)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        if (ids.Count == 0) return "Bạn hiện chưa có lịch dạy nào vì chưa được phân công lớp.";
        var now = TimeHelper.NowVN();
        var rawClasses = await _db.ClassSchedules.AsNoTracking()
            .Include(s => s.ClubLocation)
            .Where(s => ids.Contains(s.Id) && s.IsActive)
            .ToListAsync(cancellationToken);
        // Sắp xếp trong bộ nhớ: TimeSpan không ORDER BY được ở tầng DB (SQLite trong test).
        var classes = rawClasses.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"Hôm nay ({now:dd/MM/yyyy}, {DayLabelVung(now.DayOfWeek)}):");
        var todayClasses = classes.Where(c => c.DayOfWeek == now.DayOfWeek).ToList();
        if (todayClasses.Count == 0) sb.AppendLine("Hôm nay bạn không có buổi dạy nào trong lịch lớp.");
        foreach (var c in todayClasses)
            sb.AppendLine($"- {c.StartTime:hh\\:mm}–{c.EndTime:hh\\:mm}: [{c.ClassCode ?? ("#" + c.Id)}] {c.Name}" + (c.ClubLocation != null ? $" tại {c.ClubLocation.Name}" : "") + ".");
        sb.AppendLine("Lịch dạy cả tuần:");
        foreach (var c in classes)
            sb.AppendLine($"- {DayLabelVung(c.DayOfWeek)} {c.StartTime:hh\\:mm}–{c.EndTime:hh\\:mm}: [{c.ClassCode ?? ("#" + c.Id)}] {c.Name}.");
        return sb.ToString().Trim();
    }

    /// <summary>Thống kê điểm danh QR của các lớp HLV phụ trách (tháng này + tổng).</summary>
    public async Task<string> GetMyAttendanceStatisticsAsync(string coachUserId, CancellationToken cancellationToken = default)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        if (ids.Count == 0) return "Bạn hiện chưa được phân công phụ trách lớp nào.";
        var now = TimeHelper.NowVN();
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var monthCount = await _db.AttendanceRecords.AsNoTracking()
            .CountAsync(a => a.ClassId != null && ids.Contains(a.ClassId.Value) && a.CheckInTime >= monthStart, cancellationToken);
        var totalCount = await _db.AttendanceRecords.AsNoTracking()
            .CountAsync(a => a.ClassId != null && ids.Contains(a.ClassId.Value), cancellationToken);
        // Vắng theo đặt chỗ hôm nay/tuần: NoShow của lớp thuộc phân công.
        var today = now.Date;
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var noShowWeek = await _db.ClassBookings.AsNoTracking()
            .Where(b => ids.Contains(b.ScheduleId) && b.Status == BookingStatus.NoShow && b.BookingDate >= weekStart && b.BookingDate < weekStart.AddDays(7))
            .CountAsync(cancellationToken);
        var attendedWeek = await _db.ClassBookings.AsNoTracking()
            .Where(b => ids.Contains(b.ScheduleId) && b.Status == BookingStatus.Attended && b.BookingDate >= weekStart && b.BookingDate < weekStart.AddDays(7))
            .CountAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine("THỐNG KÊ ĐIỂM DANH CÁC LỚP CỦA BẠN (QR + đặt chỗ):");
        sb.AppendLine($"- Lượt điểm danh QR tháng này: {monthCount}; tổng từ trước: {totalCount}.");
        sb.AppendLine($"- Tuần này (đặt chỗ): đi tập {attendedWeek}, vắng mặt (NoShow) {noShowWeek}.");
        return sb.ToString().Trim();
    }

    /// <summary>Danh sách võ sinh của lớp HLV phân công (chỉ tên + trình độ; không thông tin nhạy cảm).</summary>
    public async Task<string> GetClassMembersAsync(string coachUserId, int? classId, CancellationToken cancellationToken = default)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        if (ids.Count == 0) return "Bạn hiện chưa được phân công phụ trách lớp nào.";
        var targetIds = classId.HasValue ? ids.Where(id => id == classId.Value).ToList() : ids;
        if (classId.HasValue && targetIds.Count == 0)
            return "Bạn không được phân công phụ trách lớp được hỏi nên trợ lý không tra cứu danh sách võ sinh của lớp đó.";
        var enrollments = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .Where(e => targetIds.Contains(e.ClassId) && e.Status == "Active")
            .OrderBy(e => e.ClassId).ThenBy(e => e.Member!.FullName)
            .ToListAsync(cancellationToken);
        if (enrollments.Count == 0) return "Các lớp của bạn hiện chưa có võ sinh xếp lớp cố định.";
        var sb = new StringBuilder();
        var currentClass = 0;
        foreach (var e in enrollments)
        {
            if (e.ClassId != currentClass)
            {
                currentClass = e.ClassId;
                var cls = await _db.ClassSchedules.AsNoTracking().Where(s => s.Id == e.ClassId).Select(s => new { s.ClassCode, s.Name }).FirstOrDefaultAsync(cancellationToken);
                sb.AppendLine($"Lớp [{cls?.ClassCode ?? ("#" + e.ClassId)}] {cls?.Name}:");
            }
            sb.AppendLine($"- #{e.MemberId} {e.Member?.FullName}" + (string.IsNullOrWhiteSpace(e.Member?.Level) ? "" : $" (trình độ {e.Member!.Level})") + ".");
        }
        return sb.ToString().Trim();
    }

    /// <summary>
    /// Resolve võ sinh theo tên trong phạm vi lớp của HLV: chỉ chấp nhận khi
    /// có đúng 1 võ sinh Active khớp tên (không dấu). Nhiều/không khớp thì
    /// trả về ghi chú liệt kê tối đa 5 ứng viên trong phạm vi để HLV chọn lại.
    /// Không bao giờ tra theo tên ngoài phạm vi lớp của HLV.
    /// </summary>
    public async Task<(int? MemberId, string? AmbiguityNote)> ResolveCoachMemberByNameAsync(string coachUserId, string question, CancellationToken cancellationToken = default)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        if (ids.Count == 0) return (null, "Bạn hiện chưa được phân công phụ trách lớp nào.");

        var explicitId = AiIntentService.ExtractMentionedMemberId(question);
        if (explicitId != null) return (explicitId, null);

        var normalizedQuestion = AiFaqService.Normalize(question);
        if (string.IsNullOrWhiteSpace(normalizedQuestion)) return (null, null);

        var candidates = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .Where(e => ids.Contains(e.ClassId) && e.Status == "Active" && e.Member != null && !e.Member.IsDeleted)
            .Select(e => new { e.MemberId, Name = e.Member!.FullName })
            .ToListAsync(cancellationToken);

        var matches = candidates
            .Where(c => !string.IsNullOrWhiteSpace(c.Name)
                && normalizedQuestion.Contains(AiFaqService.Normalize(c.Name), StringComparison.Ordinal))
            .GroupBy(c => c.MemberId)
            .Select(g => g.First())
            .ToList();

        if (matches.Count == 1) return (matches[0].MemberId, null);
        if (matches.Count > 1)
        {
            var names = string.Join(", ", matches.Take(5).Select(m => $"{m.Name} (#{m.MemberId})"));
            return (null, $"Có {matches.Count} võ sinh cùng khớp tên trong lớp của bạn: {names}. Bạn nêu rõ mã #... của võ sinh cần xem.");
        }
        return (null, "Không tìm thấy võ sinh nào khớp tên trong các lớp bạn phụ trách.");
    }

    private async Task<bool> CoachOwnsMemberAsync(string coachUserId, int memberId, CancellationToken cancellationToken)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        return ids.Count > 0 && await _db.ClassEnrollments.AsNoTracking()
            .AnyAsync(e => ids.Contains(e.ClassId) && e.MemberId == memberId && e.Status == "Active", cancellationToken);
    }

    /// <summary>Lịch sử điểm danh của MỘT võ sinh thuộc lớp HLV phụ trách.</summary>
    public async Task<string> GetMemberAttendanceAsync(string coachUserId, int memberId, CancellationToken cancellationToken = default)
    {
        if (!await CoachOwnsMemberAsync(coachUserId, memberId, cancellationToken))
            return "Võ sinh được hỏi không thuộc lớp nào bạn phụ trách nên trợ lý không tra cứu được.";
        var member = await _db.Members.AsNoTracking().Where(m => m.Id == memberId).Select(m => m.FullName).FirstOrDefaultAsync(cancellationToken);
        var now = TimeHelper.NowVN();
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var monthCount = await _db.AttendanceRecords.AsNoTracking().CountAsync(a => a.MemberId == memberId && a.CheckInTime >= monthStart, cancellationToken);
        var recent = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.MemberId == memberId).OrderByDescending(a => a.CheckInTime).Take(10)
            .Select(a => a.CheckInTime).ToListAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"ĐIỂM DANH CỦA {member ?? "võ sinh"}:");
        sb.AppendLine($"- Tháng này: {monthCount} buổi điểm danh QR.");
        sb.AppendLine(recent.Count == 0 ? "- Chưa có lịch sử điểm danh." : "- Gần nhất: " + string.Join(", ", recent.Select(t => t.ToString("dd/MM/yyyy HH:mm"))));
        return sb.ToString().Trim();
    }

    /// <summary>Tiến độ/nhận xét của MỘT võ sinh thuộc lớp HLV phụ trách.</summary>
    public async Task<string> GetMemberProgressAsync(string coachUserId, int memberId, CancellationToken cancellationToken = default)
    {
        if (!await CoachOwnsMemberAsync(coachUserId, memberId, cancellationToken))
            return "Võ sinh được hỏi không thuộc lớp nào bạn phụ trách nên trợ lý không tra cứu được.";
        var rows = await _db.ProgressNotes.AsNoTracking()
            .Where(p => p.MemberId == memberId).OrderByDescending(p => p.Date).Take(10)
            .Select(p => new { p.Date, p.CoachName, p.Note }).ToListAsync(cancellationToken);
        var level = await _db.Members.AsNoTracking().Where(m => m.Id == memberId).Select(m => m.Level).FirstOrDefaultAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"TIẾN ĐỘ (trình độ hiện tại: {(string.IsNullOrWhiteSpace(level) ? "chưa ghi" : level)}):");
        if (rows.Count == 0) sb.AppendLine("- Chưa có nhận xét tiến độ nào.");
        foreach (var r in rows) sb.AppendLine($"- {r.Date:dd/MM/yyyy} bởi {r.CoachName}: {r.Note}");
        return sb.ToString().Trim();
    }

    /// <summary>Thống kê hoạt động dạy của HLV: số buổi lớp đã diễn ra theo lịch + điểm danh lớp tháng này.</summary>
    public async Task<string> GetMyTeachingStatisticsAsync(string coachUserId, CancellationToken cancellationToken = default)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        if (ids.Count == 0) return "Bạn hiện chưa được phân công phụ trách lớp nào.";
        var now = TimeHelper.NowVN();
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var sessionsThisMonth = await _db.AttendanceRecords.AsNoTracking()
            .CountAsync(a => a.ClassId != null && ids.Contains(a.ClassId.Value) && a.CheckInTime >= monthStart, cancellationToken);
        var lastCheckIn = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.ClassId != null && ids.Contains(a.ClassId.Value))
            .OrderByDescending(a => a.CheckInTime).Select(a => (DateTime?)a.CheckInTime).FirstOrDefaultAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"HOẠT ĐỘNG DẠY CỦA BẠN:");
        sb.AppendLine($"- Số lớp phụ trách: {ids.Count}.");
        sb.AppendLine($"- Lượt điểm danh QR trong các lớp của bạn tháng này: {sessionsThisMonth}.");
        sb.AppendLine(lastCheckIn.HasValue ? $"- Buổi gần nhất có ghi nhận điểm danh: {lastCheckIn.Value:dd/MM/yyyy HH:mm}." : "- Chưa có buổi nào có ghi nhận điểm danh.");
        return sb.ToString().Trim();
    }

    // =====================================================
    // Tool bổ sung theo intent: số liệu tính trực tiếp từ DB, không đếm bằng chuỗi CoachName.
    // =====================================================

    /// <summary>Tổng võ sinh hợp lệ = Member chưa xóa mềm và không phải HLV/Trợ giảng.</summary>
    public async Task<string> GetClubMemberCountAsync(CancellationToken cancellationToken = default)
    {
        var (now, monthStart, nextMonthStart, _) = Periods();
        _ = now;
        var total = await _db.Members.AsNoTracking()
            .CountAsync(m => m.Category != "HLV" && m.Category != "Trợ giảng" && !m.IsDeleted, cancellationToken);
        var active = await _db.Members.AsNoTracking()
            .Where(m => m.Category != "HLV" && m.Category != "Trợ giảng" && !m.IsDeleted &&
                _db.MemberSubscriptions.Any(s => s.MemberId == m.Id && s.Status == SubscriptionStatus.Active && s.EndDate >= DateTime.Today))
            .CountAsync(cancellationToken);
        var newThisMonth = await _db.Members.AsNoTracking()
            .CountAsync(m => m.Category != "HLV" && m.Category != "Trợ giảng" && !m.IsDeleted &&
                m.JoinDate >= monthStart && m.JoinDate < nextMonthStart, cancellationToken);
        return $"Tổng số võ sinh toàn CLB: {total} (đang còn gói hợp lệ: {active}; gia nhập mới tháng này theo ngày gia nhập: {newThisMonth}). " +
               "Số này loại trừ hồ sơ HLV/Trợ giảng và hồ sơ đã xóa mềm.";
    }

    /// <summary>
    /// Tổng HLV toàn CLB: hợp nhất (distinct) CoachUserId đang được phân công vào lớp Active
    /// và hồ sơ Member HLV/Trợ giảng còn hoạt động có liên kết UserId. Một HLV dạy nhiều lớp
    /// chỉ đếm một lần. Không dùng chuỗi CoachName làm nguồn đếm.
    /// </summary>
    public async Task<string> GetClubCoachCountAsync(CancellationToken cancellationToken = default)
    {
        var assignedIds = await _db.ClassSchedules.AsNoTracking()
            .Where(s => s.IsActive && s.CoachUserId != null && s.CoachUserId != "")
            .Select(s => s.CoachUserId!)
            .Distinct()
            .ToListAsync(cancellationToken);
        var profileIds = await _db.Members.AsNoTracking()
            .Where(m => (m.Category == "HLV" || m.Category == "Trợ giảng") && !m.IsDeleted && m.UserId != null && m.UserId != "")
            .Select(m => m.UserId!)
            .Distinct()
            .ToListAsync(cancellationToken);
        var all = assignedIds.Union(profileIds, StringComparer.OrdinalIgnoreCase).ToList();
        var legacyOnly = await _db.ClassSchedules.AsNoTracking()
            .CountAsync(s => s.IsActive && (s.CoachUserId == null || s.CoachUserId == "") && s.CoachName != "", cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"Tổng số HLV toàn CLB: {all.Count} tài khoản khác nhau (đang được phân công vào lớp: {assignedIds.Count}; có hồ sơ HLV còn hoạt động: {profileIds.Count}).");
        if (legacyOnly > 0)
            sb.AppendLine($"Lưu ý dữ liệu: còn {legacyOnly} lớp đang hoạt động chưa liên kết CoachUserId (chỉ có tên HLV dạng chuỗi) nên chưa tính vào tổng theo ID; cần Admin gán lại HLV theo tài khoản để số liệu chính xác tuyệt đối.");
        return sb.ToString().Trim();
    }

    public async Task<string> GetClubClassCountAsync(CancellationToken cancellationToken = default)
    {
        var active = await _db.ClassSchedules.AsNoTracking().CountAsync(s => s.IsActive, cancellationToken);
        var total = await _db.ClassSchedules.AsNoTracking().CountAsync(cancellationToken);
        return $"Tổng số lớp đang hoạt động: {active} (tổng số lớp trong hệ thống gồm cả đã ngừng/kết thúc: {total}).";
    }

    /// <summary>Số võ sinh Active theo từng lớp Active, sắp xếp giảm dần — tính trực tiếp từ ClassEnrollments.</summary>
    public async Task<string> GetClassMemberCountsAsync(CancellationToken cancellationToken = default)
    {
        var raw = await _db.ClassSchedules.AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => new { s.Id, s.Name, s.ClassCode, EnrolledCount = s.Enrollments.Count(e => e.Status == "Active") })
            .ToListAsync(cancellationToken);
        if (raw.Count == 0) return "CLB hiện chưa có lớp nào đang hoạt động.";
        var ordered = raw.OrderByDescending(x => x.EnrolledCount).ThenBy(x => x.Name).ToList();
        var sb = new StringBuilder("Số võ sinh đang xếp lớp theo từng lớp đang hoạt động:");
        foreach (var c in ordered)
            sb.AppendLine($"- {c.Name}{(string.IsNullOrWhiteSpace(c.ClassCode) ? "" : $" ({c.ClassCode})")}: {c.EnrolledCount} võ sinh.");
        return sb.ToString().Trim();
    }

    /// <summary>
    /// Số HLV phân công vào một lớp cụ thể (theo classId tường minh từ câu hỏi/host).
    /// Mô hình hiện tại mỗi lớp tối đa 1 CoachUserId, nên kết quả luôn 0 hoặc 1 —
    /// trả lời đúng sự thật đó thay vì đoán nhiều HLV theo chuỗi tên.
    /// </summary>
    public async Task<string> GetClassCoachCountAsync(int? classId, CancellationToken cancellationToken = default)
    {
        if (classId == null)
        {
            var perClass = await _db.ClassSchedules.AsNoTracking()
                .Where(s => s.IsActive)
                .Select(s => new { s.Id, s.Name, s.ClassCode, s.CoachUserId, s.CoachName })
                .ToListAsync(cancellationToken);
            if (perClass.Count == 0) return "CLB hiện chưa có lớp nào đang hoạt động.";
            var sb = new StringBuilder("Số HLV được phân công theo từng lớp đang hoạt động (mỗi lớp hiện tối đa 1 HLV phụ trách theo CoachUserId):");
            foreach (var c in perClass.OrderBy(x => x.Name))
            {
                var code = string.IsNullOrWhiteSpace(c.ClassCode) ? "" : $" ({c.ClassCode})";
                sb.AppendLine(string.IsNullOrWhiteSpace(c.CoachUserId)
                    ? $"- {c.Name}{code}: chưa liên kết tài khoản HLV (CoachName chuỗi: {(string.IsNullOrWhiteSpace(c.CoachName) ? "trống" : c.CoachName)})."
                    : $"- {c.Name}{code}: 1 HLV phụ trách.");
            }
            return sb.ToString().Trim();
        }

        var cls = await _db.ClassSchedules.AsNoTracking()
            .Where(s => s.Id == classId.Value)
            .Select(s => new { s.Id, s.Name, s.ClassCode, s.CoachUserId, s.CoachName, s.IsActive })
            .FirstOrDefaultAsync(cancellationToken);
        if (cls == null) return $"Không tìm thấy lớp với mã số {classId.Value}.";
        var codeText = string.IsNullOrWhiteSpace(cls.ClassCode) ? "" : $" ({cls.ClassCode})";
        if (!string.IsNullOrWhiteSpace(cls.CoachUserId))
            return $"Lớp “{cls.Name}”{codeText} hiện có 1 HLV phụ trách theo tài khoản được phân công.";
        return $"Lớp “{cls.Name}”{codeText} chưa liên kết tài khoản HLV theo CoachUserId" +
               (string.IsNullOrWhiteSpace(cls.CoachName) ? "." : $" (chỉ có tên chuỗi: {cls.CoachName}).") +
               " Mô hình hiện tại mỗi lớp tối đa 1 HLV phụ trách.";
    }

    /// <summary>Hồ sơ của chính HLV: Member liên kết theo UserId phía server (không nhận từ client).</summary>
    public async Task<string> GetCoachOwnProfileAsync(string coachUserId, CancellationToken cancellationToken = default)
    {
        var member = await _db.Members.AsNoTracking()
            .FirstOrDefaultAsync(m => m.UserId == coachUserId && !m.IsDeleted, cancellationToken);
        if (member == null)
            return "Tài khoản của bạn chưa liên kết hồ sơ Member/HLV trong hệ thống. Vui lòng nhờ Admin/Staff bổ sung hồ sơ để trợ lý tra cứu được.";
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        return $"Hồ sơ HLV của bạn: {member.FullName}" +
               (string.IsNullOrWhiteSpace(member.Level) ? "" : $", trình độ/chuyên môn: {member.Level}") +
               $". Bạn đang phụ trách {ids.Count} lớp.";
    }

    /// <summary>
    /// Tình trạng gói mức cần thiết cho Coach: chỉ trạng thái/còn buổi/còn hạn,
    /// KHÔNG trả giá tiền. Chỉ cho võ sinh thuộc lớp HLV phụ trách.
    /// </summary>
    public async Task<string> GetMemberPackageStatusForCoachAsync(string coachUserId, int memberId, CancellationToken cancellationToken = default)
    {
        if (!await CoachOwnsMemberAsync(coachUserId, memberId, cancellationToken))
            return "Võ sinh được hỏi không thuộc lớp nào bạn phụ trách nên trợ lý không tra cứu được tình trạng gói tập.";

        var member = await _db.Members.AsNoTracking()
            .Where(m => m.Id == memberId)
            .Select(m => new { m.FullName })
            .FirstOrDefaultAsync(cancellationToken);
        if (member == null) return "Không tìm thấy võ sinh được hỏi.";

        var sub = await _db.MemberSubscriptions.AsNoTracking()
            .Include(s => s.Package)
            .Where(s => s.MemberId == memberId)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync(cancellationToken);
        if (sub == null)
            return $"{member.FullName} hiện chưa có gói tập nào trong hệ thống.";

        var name = string.IsNullOrWhiteSpace(sub.Package?.Name) ? "Gói tập" : sub.Package!.Name;
        return $"{member.FullName} — Gói \"{name}\": trạng thái {StatusText(sub.Status)}; còn {sub.RemainingSessions}/{sub.TotalSessions} buổi; hạn đến {D(sub.EndDate)}.";
    }

    /// <summary>
    /// Võ sinh vắng: thuộc lớp HLV phụ trách (Active), không có AttendanceRecord trong ngày đích,
    /// và ngày đích là ngày đã qua hoặc hôm nay. Tương lai không kết luận vắng.
    /// </summary>
    public async Task<string> GetAbsentMembersAsync(string coachUserId, int? classId, DateTime? date, CancellationToken cancellationToken = default)
    {
        var (ids, _) = await ResolveCoachClassesAsync(coachUserId, cancellationToken);
        var targetIds = ids.Where(id => classId == null || id == classId.Value).ToList();
        if (targetIds.Count == 0)
            return classId != null
                ? "Bạn không được phân công phụ trách lớp được hỏi nên trợ lý không tra cứu được danh sách vắng mặt của lớp đó."
                : "Bạn hiện chưa được phân công phụ trách lớp nào.";

        var day = (date ?? TimeHelper.NowVN().AddDays(-1)).Date;
        var today = TimeHelper.NowVN().Date;
        if (day > today)
            return $"Ngày {D(day)} là ngày trong tương lai nên chưa thể xác định võ sinh vắng mặt.";

        var enrollments = await _db.ClassEnrollments.AsNoTracking()
            .Include(e => e.Member)
            .Where(e => targetIds.Contains(e.ClassId) && e.Status == "Active")
            .ToListAsync(cancellationToken);

        var presentMemberIds = new HashSet<int>();
        var dayEnd = day.AddDays(1);
        var attendanceRows = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.ClassId != null && targetIds.Contains(a.ClassId.Value)
                && a.CheckInTime >= day && a.CheckInTime < dayEnd)
            .Select(a => a.MemberId)
            .ToListAsync(cancellationToken);
        foreach (var id in attendanceRows) presentMemberIds.Add(id);

        var absent = enrollments
            .Where(e => e.Member != null && !presentMemberIds.Contains(e.MemberId))
            .OrderBy(e => e.Member!.FullName)
            .ToList();
        if (absent.Count == 0)
            return $"Ngày {D(day)}: tất cả võ sinh trong lớp bạn phụ trách đều đã có ghi nhận điểm danh.";

        var sb = new StringBuilder($"Ngày {D(day)} — võ sinh chưa có ghi nhận điểm danh trong lớp bạn phụ trách ({absent.Count} võ sinh):");
        foreach (var e in absent.Take(30))
            sb.AppendLine($"- {e.Member!.FullName}");
        if (absent.Count > 30) sb.AppendLine($"... và {absent.Count - 30} võ sinh khác.");
        return sb.ToString().Trim();
    }
}
