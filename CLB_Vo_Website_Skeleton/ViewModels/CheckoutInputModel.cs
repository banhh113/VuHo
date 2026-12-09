using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class CheckoutInputModel
{
    [Required(ErrorMessage = "Vui lòng chọn phương thức thanh toán.")]
    [RegularExpression("^(Cash|Transfer)$", ErrorMessage = "Phương thức thanh toán không hợp lệ.")]
    public string PaymentMethod { get; set; } = "";

    [StringLength(40, ErrorMessage = "Mã giảm giá không hợp lệ.")]
    [RegularExpression("^[A-Za-z0-9_-]*$", ErrorMessage = "Mã giảm giá chỉ gồm chữ, số, gạch ngang hoặc gạch dưới.")]
    public string? DiscountCode { get; set; }

    [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự.")]
    public string? Note { get; set; }
}
