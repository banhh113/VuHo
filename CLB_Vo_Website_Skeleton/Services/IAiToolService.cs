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
}
