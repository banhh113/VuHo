using CLBVo.Helpers;

namespace CLBVo.ViewModels;

public class RolePermissionViewModel
{
    public string RoleName { get; set; } = "";

    public List<string> SelectedPermissions { get; set; } = new();

    public IReadOnlyList<RolePermissionDefinition> AvailablePermissions => RolePermissionCatalog.All;
}
