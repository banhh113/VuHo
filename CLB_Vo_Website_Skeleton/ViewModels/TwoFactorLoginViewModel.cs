using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class TwoFactorLoginViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập mã xác thực")]
    public string Code { get; set; } = "";

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}
