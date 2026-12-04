using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public class RolePermission
{
    [MaxLength(256)]
    public string RoleName { get; set; } = "";

    [MaxLength(80)]
    public string PermissionKey { get; set; } = "";

    public bool IsEnabled { get; set; }
}
