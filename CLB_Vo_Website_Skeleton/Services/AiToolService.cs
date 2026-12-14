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
}
