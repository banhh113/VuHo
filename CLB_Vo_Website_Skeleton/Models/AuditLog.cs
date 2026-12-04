using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;

namespace CLBVo.Models;

public class AuditLog
{
    public long Id { get; set; }

    [MaxLength(450)]
    public string? UserId { get; set; }

    [MaxLength(256)]
    public string? UserName { get; set; }

    [Required]
    [MaxLength(100)]
    public string Action { get; set; } = "";

    [Required]
    [MaxLength(100)]
    public string EntityType { get; set; } = "";

    [MaxLength(100)]
    public string? EntityId { get; set; }

    [MaxLength(2000)]
    public string? Details { get; set; }

    [MaxLength(45)]
    public string? Ip { get; set; }

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();
}
