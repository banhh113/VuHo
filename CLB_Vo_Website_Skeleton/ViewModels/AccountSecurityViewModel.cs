using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class AccountSecurityViewModel
{
    public bool TwoFactorEnabled { get; set; }
    public bool IsAdmin { get; set; }
    public bool IsStaff { get; set; }
    public bool AdminDeadlineExpired { get; set; }
    public DateTimeOffset? AdminDeadline { get; set; }
    public string? SharedKey { get; set; }
    public string? QrCodeDataUri { get; set; }
    public string? StatusMessage { get; set; }
    public IReadOnlyList<string> RecoveryCodes { get; set; } = Array.Empty<string>();

    [Required(ErrorMessage = "Vui lòng nhập mã xác thực trong ứng dụng")]
    public string Code { get; set; } = "";
}
