using System.Security.Claims;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;

namespace CLBVo.Services;

public class AuditService : IAuditService
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditService(AppDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public void AddLog(string action, string entityType, string? entityId = null, string? details = null)
    {
        var context = _httpContextAccessor.HttpContext;
        var user = context?.User;

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = user?.FindFirstValue(ClaimTypes.NameIdentifier),
            UserName = user?.Identity?.Name,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            Ip = context?.Connection.RemoteIpAddress?.ToString(),
            CreatedAt = TimeHelper.NowVN()
        });
    }

    public async Task LogAsync(string action, string entityType, string? entityId = null, string? details = null, CancellationToken cancellationToken = default)
    {
        // Giữ hành vi cũ (lưu ngay) để không vỡ 57 chỗ gọi hiện tại.
        // Caller đang trong transaction Serializable nên dùng AddLog + tự SaveChanges
        // theo thời điểm commit của nghiệp vụ (xem IAuditService.AddLog).
        AddLog(action, entityType, entityId, details);

        var context = _httpContextAccessor.HttpContext;
        var token = cancellationToken == default
            ? (context?.RequestAborted ?? CancellationToken.None)
            : cancellationToken;
        await _db.SaveChangesAsync(token);
    }
}
