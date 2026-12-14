using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

/// <summary>
/// Kích hoạt gói tập dùng chung cho thanh toán online (AUD-01) và cấp gói thủ công (AUD-07):
/// - Tổng số buổi = SessionsPerWeekCount × 4 tuần × số tháng (không hardcode 12).
/// - Gói chưa có SessionsPerWeekCount thì LOẠI để Admin bổ sung — không tự suy đoán quyền lợi.
///   (Trường hợp đặc biệt: gói cũ 1 tháng có Chuỗi SessionsPerWeek parse rõ ràng được xử lý ở tầng gọi.)
/// - Idempotent: nếu đã có subscription với SourcePaymentId thì trả lại bản ghi cũ, không tạo thêm.
/// - Chạy trong transaction của caller (BeginTransaction ngoài) để rollback cùng lúc.
/// </summary>
public sealed class SubscriptionActivationService
{
    private readonly AppDbContext _db;

    public SubscriptionActivationService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Parse "3 buổi/tuần" / "3 buoi/tuan" / "3" rõ ràng -&gt; 3; còn lại null (không đoán).</summary>
    public static int? TryParseSessionsPerWeekCount(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var normalized = AiFaqService.Normalize(text);
        var match = System.Text.RegularExpressions.Regex.Match(normalized, @"^\s*(\d{1})\s*(buoi)?\s*(/|\s)?\s*(tuan)?\s*$");
        if (match.Success && int.TryParse(match.Groups[1].Value, out var n) && n >= 1 && n <= 7)
            return n;
        // Dạng "3 buổi mỗi tuần" vẫn rõ nghĩa; nhưng "12 buổi/tháng" là theo tháng -> KHÔNG suy ra.
        if (normalized.Contains("thang") && !normalized.Contains("tuan")) return null;
        match = System.Text.RegularExpressions.Regex.Match(normalized, @"(^|\D)(\d{1})\s+buoi(\s+moi|\s+1|\s*/|\s+tuần|\s+tuan|$)");
        if (match.Success && int.TryParse(match.Groups[2].Value, out var n2) && n2 >= 1 && n2 <= 7)
            return n2;
        return null;
    }

    /// <summary>
    /// Đọc số buổi/tuần hiệu lực của gói: ưu tiên cột số; thiếu thì parse chuỗi hiển thị;
    /// vẫn không rõ thì null (gọi phải chặn kích hoạt và báo Admin bổ sung).
    /// </summary>
    public static int? ResolveSessionsPerWeekCount(TrainingPackage package)
        => package.SessionsPerWeekCount ?? TryParseSessionsPerWeekCount(package.SessionsPerWeek);

    public static int ComputeTotalSessions(int sessionsPerWeek, int months)
        => Math.Max(0, sessionsPerWeek) * 4 * Math.Max(1, months);

    /// <summary>
    /// Tạo subscription kích hoạt cho payment đã xác nhận. Caller đang giữ transaction.
    /// Trả về (subscription, createdMoi). Ném InvalidOperationException với message tiếng Việt
    /// khi dữ liệu gói không đủ tích hợp hợp lệ nếu gói không chuẩn hoá được số buổi.
    /// </summary>
    public async Task<(MemberSubscription Subscription, bool Created)> ActivateForPaymentAsync(
        PackagePayment payment, CancellationToken cancellationToken = default)
    {
        if (payment.Status != PackagePaymentStatus.Confirmed)
            throw new InvalidOperationException("Chỉ kích hoạt gói cho thanh toán đã xác nhận.");
        if (payment.MemberId == null || payment.PackageId == null)
            throw new InvalidOperationException("Thanh toán thiếu võ sinh hoặc gói tập liên kết.");

        var existing = await _db.MemberSubscriptions
            .FirstOrDefaultAsync(s => s.SourcePaymentId == payment.Id, cancellationToken);
        if (existing != null) return (existing, false);

        var package = await _db.TrainingPackages
            .FirstOrDefaultAsync(p => p.Id == payment.PackageId.Value, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy gói tập của thanh toán.");

        var sessionsPerWeek = ResolveSessionsPerWeekCount(package)
            ?? throw new InvalidOperationException(
                $"Gói “{package.Name}” chưa có số buổi mỗi tuần dạng số rõ ràng. Admin bổ sung “Số buổi/tuần (số)” ở trang quản lý gói rồi kích hoạt lại.");
        // Thanh toán hiện tại luôn là 1 tháng (PricePerMonth) — không tự suy diễn gói dài hạn.
        const int months = 1;

        var today = TimeHelper.NowVN().Date;
        var sub = new MemberSubscription
        {
            MemberId = payment.MemberId.Value,
            PackageId = payment.PackageId.Value,
            SourcePaymentId = payment.Id,
            StartDate = today,
            EndDate = today.AddMonths(months).AddDays(-1),
            TotalSessions = ComputeTotalSessions(sessionsPerWeek, months),
            RemainingSessions = ComputeTotalSessions(sessionsPerWeek, months),
            PriceAtPurchase = payment.Amount,
            PackageNameAtPurchase = payment.PackageName ?? package.Name,
            BenefitsAtPurchase = package.Benefits,
            Status = SubscriptionStatus.Active,
            CreatedAt = TimeHelper.NowVN()
        };
        _db.MemberSubscriptions.Add(sub);
        return (sub, true);
    }

    /// <summary>
    /// Chốt hết hạn gói (AUD-02): Active + EndDate &lt; hôm nay -&gt; Expired;
    /// Active + RemainingSessions &lt;= 0 + StartDate &lt;= hôm nay -&gt; Expired (hết buổi).
    /// Gói Paused/Cancelled không động vào. Trả về số gói đã chốt.
    /// Caller chịu trách nhiệm transaction và audit nếu cần.
    /// </summary>
    public async Task<int> ExpireOverdueSubscriptionsAsync(DateTime? asOfDate = null, CancellationToken cancellationToken = default)
    {
        var today = (asOfDate ?? TimeHelper.NowVN()).Date;
        var overdue = await _db.MemberSubscriptions
            .Where(s => s.Status == SubscriptionStatus.Active && s.StartDate <= today
                && (s.EndDate.Date < today || s.RemainingSessions <= 0))
            .ToListAsync(cancellationToken);
        foreach (var sub in overdue)
        {
            sub.Status = SubscriptionStatus.Expired;
        }
        if (overdue.Count > 0)
            await _db.SaveChangesAsync(cancellationToken);
        return overdue.Count;
    }
}
