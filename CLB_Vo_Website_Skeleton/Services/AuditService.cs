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

    public async Task LogAsync(string action, string entityType, string? entityId = null, string? details = null)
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

        await _db.SaveChangesAsync(context?.RequestAborted ?? CancellationToken.None);
    }
}
