using Microsoft.AspNetCore.Mvc;

namespace CLBVo.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequireRolePermissionAttribute : TypeFilterAttribute
{
    public RequireRolePermissionAttribute(string permissionKey) : base(typeof(RolePermissionFilter))
    {
        Arguments = new object[] { permissionKey };
    }
}
