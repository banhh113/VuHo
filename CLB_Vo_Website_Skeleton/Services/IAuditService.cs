namespace CLBVo.Services;

public interface IAuditService
{
    /// <summary>
    /// Ghi audit log và lưu ngay (SaveChanges). Đây là hành vi mặc định cũ của toàn hệ thống:
    /// 57 chỗ gọi hiện tại đều dựa vào việc audit được lưu cùng lúc — không đổi mặc định này
    /// để tránh làm mất audit log khi caller quên SaveChanges.
    /// </summary>
    Task LogAsync(string action, string entityType, string? entityId = null, string? details = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Chỉ thêm bản ghi audit vào ChangeTracker, KHÔNG SaveChanges. Dùng khi caller đang
    /// nằm trong transaction và muốn tự quyết định thời điểm commit (tránh việc audit
    /// vô tình commit luôn các thay đổi chưa hoàn tất của transaction đang mở).
    /// Caller chịu trách nhiệm gọi SaveChangesAsync sau đó.
    /// </summary>
    void AddLog(string action, string entityType, string? entityId = null, string? details = null);
}
