namespace CLBVo.ViewModels;

public class InactiveAccountViewModel
{
    public string Email { get; set; } = "";
    public string RoleNames { get; set; } = "";
    public DateTime LastLoginAt { get; set; }
    public int InactiveDays { get; set; }
}
