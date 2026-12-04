using System.Security.Claims;

namespace CLBVo.Services;

public interface IRolePermissionService
{
    Task<bool> HasPermissionAsync(ClaimsPrincipal user, string permissionKey, CancellationToken cancellationToken = default);

    Task<HashSet<string>> GetPermissionsAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default);
}
