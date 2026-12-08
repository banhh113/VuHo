using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public class UserActivity
{
    [Key, MaxLength(450)]
    public string UserId { get; set; } = "";

    public DateTime LastLoginAt { get; set; }

    public DateTime? InactivityAlertSentAt { get; set; }
}
