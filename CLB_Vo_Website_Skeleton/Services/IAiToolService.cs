namespace CLBVo.Services;

/// <summary>
/// Hợp đồng tối thiểu cho AiToolService để phục vụ kiểm thử (unit test dùng fake).
/// AiToolService hiện là sealed class; interface này chỉ khai báo các tool
/// được AiAssistantService gọi để orchestrator không phụ thuộc trực tiếp class cụ thể.
/// </summary>
public interface IAiToolService
{
    Task<string> GetPublicCatalogAsync(CancellationToken cancellationToken = default);
    static string ExplainSubscriptionStatus() => AiToolService.ExplainSubscriptionStatus();
    Task<string> GetMySubscriptionAsync(int memberId, CancellationToken cancellationToken = default);
    Task<string> GetMyAttendanceAsync(int memberId, int take = 10, CancellationToken cancellationToken = default);
    Task<string> GetMyBookingsAsync(int memberId, CancellationToken cancellationToken = default);
    Task<string> GetClubOverviewAsync(CancellationToken cancellationToken = default);
    Task<string> GetRevenueStatisticsAsync(AiScope scope, string? staffUserId, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task<string> GetMemberStatisticsAsync(CancellationToken cancellationToken = default);
    Task<string> GetExpiringSubscriptionsAsync(int withinDays = 7, CancellationToken cancellationToken = default);
    Task<string> GetActiveSubscriptionsAsync(CancellationToken cancellationToken = default);
    Task<string> GetFinancialSummaryAsync(CancellationToken cancellationToken = default);
    Task<string> GetAttendanceStatisticsAsync(CancellationToken cancellationToken = default);
    Task<string> GetPendingRegistrationsAsync(CancellationToken cancellationToken = default);
    Task<string> GetInventoryStatisticsAsync(CancellationToken cancellationToken = default);
    Task<string> GetBestSellersAsync(CancellationToken cancellationToken = default);
    Task<string> GetUpcomingEventsAsync(CancellationToken cancellationToken = default);
    Task<string> GetStaffOwnSummaryAsync(string staffUserId, CancellationToken cancellationToken = default);
    Task<bool> StaffCanSeeInventoryAsync(System.Security.Claims.ClaimsPrincipal user, CancellationToken cancellationToken = default);

    // HLV (Coach): mọi UserId lấy từ server context; dữ liệu giới hạn theo phân công lớp thật.
    Task<string> GetMyClassesAsync(string coachUserId, CancellationToken cancellationToken = default);
    Task<string> GetMyClassStatisticsAsync(string coachUserId, CancellationToken cancellationToken = default);
    Task<string> GetMyScheduleAsync(string coachUserId, CancellationToken cancellationToken = default);
    Task<string> GetMyAttendanceStatisticsAsync(string coachUserId, CancellationToken cancellationToken = default);
    Task<string> GetClassMembersAsync(string coachUserId, int? classId, CancellationToken cancellationToken = default);
    Task<string> GetMemberAttendanceAsync(string coachUserId, int memberId, CancellationToken cancellationToken = default);
    Task<string> GetMemberProgressAsync(string coachUserId, int memberId, CancellationToken cancellationToken = default);
    Task<string> GetMyTeachingStatisticsAsync(string coachUserId, CancellationToken cancellationToken = default);

    // --- Tool bổ sung (intents chuyên biệt, số liệu tính trực tiếp từ DB) ---
    /// <summary>Tổng số võ sinh hợp lệ toàn CLB (loại HLV/Trợ giảng, loại đã xóa mềm).</summary>
    Task<string> GetClubMemberCountAsync(CancellationToken cancellationToken = default);
    /// <summary>Tổng số HLV toàn CLB (distinct CoachUserId đang phân công + hồ sơ Member gắn CoachUserId còn hoạt động; không dùng chuỗi tên).</summary>
    Task<string> GetClubCoachCountAsync(CancellationToken cancellationToken = default);
    /// <summary>Tổng số lớp đang hoạt động toàn CLB (chỉ lớp Active).</summary>
    Task<string> GetClubClassCountAsync(CancellationToken cancellationToken = default);
    /// <summary>Số võ sinh đang xếp lớp theo từng lớp Active (Admin).</summary>
    Task<string> GetClassMemberCountsAsync(CancellationToken cancellationToken = default);
    /// <summary>Số HLV được phân công vào một lớp (theo classId tường minh); classId null = mọi lớp Active.</summary>
    Task<string> GetClassCoachCountAsync(int? classId, CancellationToken cancellationToken = default);
    /// <summary>Hồ sơ của chính HLV đang đăng nhập (Member liên kết theo UserId phía server).</summary>
    Task<string> GetCoachOwnProfileAsync(string coachUserId, CancellationToken cancellationToken = default);
    /// <summary>Tình trạng gói của MỘT võ sinh thuộc lớp HLV phụ trách — chỉ mức cần thiết (trạng thái/còn buổi/còn hạn), không giá.</summary>
    Task<string> GetMemberPackageStatusForCoachAsync(string coachUserId, int memberId, CancellationToken cancellationToken = default);
    /// <summary>Võ sinh vắng trong lớp HLV phụ trách: không có AttendanceRecord trong ngày đích (mặc định hôm qua).</summary>
    Task<string> GetAbsentMembersAsync(string coachUserId, int? classId, DateTime? date, CancellationToken cancellationToken = default);
    /// <summary>Resolve võ sinh theo tên trong các lớp HLV phụ trách: 1 khớp duy nhất -&gt; MemberId; 0/nhiều khớp -&gt; null (kèm ghi chú ứng viên trong phạm vi).</summary>
    Task<(int? MemberId, string? AmbiguityNote)> ResolveCoachMemberByNameAsync(string coachUserId, string question, CancellationToken cancellationToken = default);
}
