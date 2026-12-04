namespace CLBVo.Services;

public interface IAuditService
{
    Task LogAsync(string action, string entityType, string? entityId = null, string? details = null);
}
