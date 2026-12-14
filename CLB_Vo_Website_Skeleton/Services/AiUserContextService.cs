using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

/// <summary>
/// Vai trò hiệu lực của người đang dùng AI, suy ra tại server từ phiên đăng nhập.
/// Không bao giờ nhận Role/MemberId từ trình duyệt gửi lên.
/// </summary>
public enum AiScope
{
    Public = 0,
    Member = 1,
    Staff = 2,
    Admin = 3,
    Coach = 4
}

public sealed record AiUserContext(
    string? UserId,
    int? MemberId,
    AiScope Scope,
    bool IsAuthenticated);

public interface IAiUserContextService
{
    Task<AiUserContext> ResolveAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default);
}

/// <summary>
/// Xác định danh tính AI từ ClaimsPrincipal đã xác thực phía server:
/// Admin &gt; Staff &gt; Member &gt; khách. MemberId được tra từ bảng Members theo
/// UserId của Identity (đúng cách MemberPortalController đang làm), không đọc từ client.
/// </summary>
public sealed class AiUserContextService : IAiUserContextService
{
    private readonly Data.AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public AiUserContextService(Data.AppDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<AiUserContext> ResolveAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return new AiUserContext(null, null, AiScope.Public, false);

        var userId = _userManager.GetUserId(user);
        if (string.IsNullOrWhiteSpace(userId))
            return new AiUserContext(null, null, AiScope.Public, false);

        var scope =
            user.IsInRole("Admin") ? AiScope.Admin :
            user.IsInRole("Staff") ? AiScope.Staff :
            user.IsInRole("Coach") ? AiScope.Coach :
            AiScope.Member;

        int? memberId = null;
        if (scope != AiScope.Admin)
        {
            memberId = await _db.Members
                .AsNoTracking()
                .Where(m => m.UserId == userId && !m.IsDeleted)
                .Select(m => (int?)m.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return new AiUserContext(userId, memberId, scope, true);
    }
}
