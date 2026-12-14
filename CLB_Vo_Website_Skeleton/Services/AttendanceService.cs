using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

/// <summary>
/// Nghiệp vụ điểm danh dùng chung cho QR và HLV (đợt 11/đợt 4–5).
/// - QR: validate gói đã bắt đầu/còn hạn/còn buổi, trừ đúng 1 buổi, gắn MemberSubscriptionId + ClassId.
/// - HLV điểm danh tay: validate gói còn hiệu lực, gắn đúng MemberSubscriptionId + ClassId,
///   nhưng KHÔNG trừ buổi (quyết định nghiệp vụ đã chốt — giữ nguyên).
/// - Hủy điểm danh tay: chỉ xóa bản ghi tay không trừ buổi; bản ghi QR (đã trừ buổi) không
///   cho hủy ở màn HLV để tránh mất buổi không hoàn.
/// Caller chịu trách nhiệm transaction/lock và authorization lớp.
/// </summary>
public sealed class AttendanceService
{
    private readonly AppDbContext _db;

    public AttendanceService(AppDbContext db) => _db = db;

    /// <summary>Gói đang dùng được tại ngày: Active, đã bắt đầu, chưa hết hạn, còn buổi. Ưu tiên kết thúc muộn nhất.</summary>
    public async Task<MemberSubscription?> FindUsableSubscriptionAsync(
        int memberId, DateTime day, CancellationToken cancellationToken = default,
        bool includePackage = false)
    {
        var query = _db.MemberSubscriptions
            .Where(s => s.MemberId == memberId
                && s.Status == SubscriptionStatus.Active
                && s.StartDate <= day
                && s.EndDate >= day
                && s.RemainingSessions > 0);
        if (includePackage) query = query.Include(s => s.Package);
        return await query.OrderByDescending(s => s.EndDate).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Ghi điểm danh tay của HLV: phải có gói dùng được trong ngày; gắn subscription + lớp.
    /// Không trừ buổi. Trả về (record, null) khi thành công hoặc (null, lỗi tiếng Việt).
    /// Chống trùng theo Member+Class+ngày (bản ghi tay lẫn QR đã có trong ngày đều chặn).
    /// </summary>
    public async Task<(AttendanceRecord? Record, string? Error)> RecordCoachAttendanceAsync(
        int classId, int memberId, DateTime day, string? note,
        CancellationToken cancellationToken = default)
    {
        var dayStart = day.Date;
        var existing = await _db.AttendanceRecords
            .FirstOrDefaultAsync(a => a.ClassId == classId && a.MemberId == memberId
                && a.CheckInTime >= dayStart && a.CheckInTime < dayStart.AddDays(1), cancellationToken);
        if (existing != null)
            return (null, "Võ sinh này đã có mặt trong buổi này (điểm danh trùng bị bỏ qua).");

        var subscription = await FindUsableSubscriptionAsync(memberId, dayStart, cancellationToken);
        if (subscription == null)
            return (null, "Võ sinh chưa có gói tập đang hoạt động, còn hạn và còn buổi trong ngày này nên không thể điểm danh.");

        var record = new AttendanceRecord
        {
            MemberId = memberId,
            MemberSubscriptionId = subscription.Id,
            ClassId = classId,
            CheckInTime = dayStart == TimeHelper.NowVN().Date
                ? TimeHelper.NowVN()
                : dayStart.Add(TimeHelper.NowVN().TimeOfDay),
            Note = note
        };
        _db.AttendanceRecords.Add(record);
        return (record, null);
    }

    /// <summary>
    /// Hủy bản ghi điểm danh tay (không trừ buổi). Bản ghi QR đã trừ buổi
    /// (Note bắt đầu "Điểm danh QR") bị từ chối hủy ở đây để tránh mất buổi.
    /// </summary>
    public async Task<(bool Removed, string? Error)> RemoveCoachAttendanceAsync(
        int classId, int memberId, DateTime day, CancellationToken cancellationToken = default)
    {
        var dayStart = day.Date;
        var record = await _db.AttendanceRecords
            .FirstOrDefaultAsync(a => a.ClassId == classId && a.MemberId == memberId
                && a.CheckInTime >= dayStart && a.CheckInTime < dayStart.AddDays(1), cancellationToken);
        if (record == null)
            return (false, "Không tìm thấy bản ghi điểm danh để hủy.");
        if (record.Note != null && record.Note.StartsWith("Điểm danh QR", StringComparison.Ordinal))
            return (false, "Bản ghi này là điểm danh QR đã trừ buổi nên không hủy ở màn hình HLV. Liên hệ Admin nếu cần xử lý.");
        _db.AttendanceRecords.Remove(record);
        return (true, null);
    }
}
