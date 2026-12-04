using System.Security.Claims;
using CLBVo.Data;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public sealed class RolePermissionService : IRolePermissionService
{
    private readonly AppDbContext _db;

    public RolePermissionService(AppDbContext db) => _db = db;

    public async Task<bool> HasPermissionAsync(
        ClaimsPrincipal user,
        string permissionKey,
        CancellationToken cancellationToken = default)
    {
        if (user.IsInRole("Admin")) return true;

        var roleNames = user.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct().ToArray();
        if (roleNames.Length == 0) return false;

        return await _db.RolePermissions
            .AsNoTracking()
            .AnyAsync(
                permission => permission.IsEnabled
                    && permission.PermissionKey == permissionKey
                    && roleNames.Contains(permission.RoleName),
                cancellationToken);
    }

    public async Task<HashSet<string>> GetPermissionsAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken = default)
    {
        var roleNames = user.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct().ToArray();
        if (roleNames.Length == 0) return new HashSet<string>();

        return await _db.RolePermissions
            .AsNoTracking()
            .Where(permission => permission.IsEnabled && roleNames.Contains(permission.RoleName))
            .Select(permission => permission.PermissionKey)
            .ToHashSetAsync(cancellationToken);
    }
}
