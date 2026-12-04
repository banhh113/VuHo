using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CLBVo.Filters;

public sealed class RolePermissionFilter : IAsyncAuthorizationFilter
{
    private readonly IRolePermissionService _permissions;
    private readonly string _permissionKey;

    public RolePermissionFilter(IRolePermissionService permissions, string permissionKey)
    {
        _permissions = permissions;
        _permissionKey = permissionKey;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.Filters.OfType<IAllowAnonymousFilter>().Any()
            || context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            return;

        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        if (await _permissions.HasPermissionAsync(context.HttpContext.User, _permissionKey, context.HttpContext.RequestAborted))
            return;

        context.Result = new ForbidResult();
    }
}
