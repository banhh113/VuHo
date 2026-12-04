using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class AddToCartInputModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Sản phẩm không hợp lệ.")]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải ít nhất là 1.")]
    public int Quantity { get; set; } = 1;
}
