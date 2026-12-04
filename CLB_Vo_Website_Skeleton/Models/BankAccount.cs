using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;

namespace CLBVo.Models;

public class BankAccount
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã ngân hàng VietQR")]
    [MaxLength(20)]
    [RegularExpression("^[A-Za-z0-9]+$", ErrorMessage = "Mã ngân hàng chỉ gồm chữ và số")]
    public string BankCode { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập tên ngân hàng")]
    [MaxLength(100)]
    public string BankName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập số tài khoản")]
    [MaxLength(50)]
    [RegularExpression("^[0-9]+$", ErrorMessage = "Số tài khoản chỉ gồm chữ số")]
    public string AccountNumber { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập tên chủ tài khoản")]
    [MaxLength(150)]
    public string AccountName { get; set; } = "";

    [MaxLength(1000)]
    public string? QrImageUrl { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();
}
