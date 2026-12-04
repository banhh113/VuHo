using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class RegistrationLookupInputModel
{
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [RegularExpression(@"^(0|\+84)(\s*\d){9}$", ErrorMessage = "Số điện thoại không đúng định dạng Việt Nam.")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mã đăng ký.")]
    [RegularExpression(@"^[Vv][Hh]-[A-Za-z0-9]{6}$", ErrorMessage = "Mã đăng ký không đúng định dạng VH-XXXXXX.")]
    public string Code { get; set; } = "";
}
