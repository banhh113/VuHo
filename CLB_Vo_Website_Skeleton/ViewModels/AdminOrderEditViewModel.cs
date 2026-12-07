using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CLBVo.ViewModels;

public class AdminOrderEditViewModel
{
    public int Id { get; set; }

    public int? MemberId { get; set; }

    [Required, StringLength(50)]
    public string PaymentMethod { get; set; } = "Cash";

    [StringLength(500)]
    public string? Note { get; set; }

    [MinLength(1, ErrorMessage = "Đơn hàng cần có ít nhất một sản phẩm.")]
    public List<AdminOrderItemEditViewModel> Items { get; set; } = new();

    public List<SelectListItem> Members { get; set; } = new();
    public List<SelectListItem> Products { get; set; } = new();
    public bool IsCancelled { get; set; }
}

public class AdminOrderItemEditViewModel
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn sản phẩm.")]
    public int ProductId { get; set; }

    [Required, StringLength(200)]
    public string ProductName { get; set; } = "";

    [Range(typeof(decimal), "0", "999999999999999999", ErrorMessage = "Đơn giá không hợp lệ.")]
    public decimal UnitPrice { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0.")]
    public int Quantity { get; set; }
}
