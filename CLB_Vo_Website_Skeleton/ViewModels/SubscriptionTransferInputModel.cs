using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class SubscriptionTransferInputModel
{
    [Range(1, int.MaxValue)]
    public int SubscriptionId { get; set; }

    [Required, StringLength(150, MinimumLength = 2)]
    public string RecipientName { get; set; } = "";

    [Required, RegularExpression(@"^(0|\+84)(\s*\d){9}$", ErrorMessage = "Số điện thoại không đúng định dạng.")]
    public string RecipientPhone { get; set; } = "";

    [Required, StringLength(500, MinimumLength = 5)]
    public string Reason { get; set; } = "";
}
