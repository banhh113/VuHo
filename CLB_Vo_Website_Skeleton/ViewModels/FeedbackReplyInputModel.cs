using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class FeedbackReplyInputModel
{
    public int FeedbackId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập nội dung phản hồi.")]
    [StringLength(1000, ErrorMessage = "Phản hồi không được vượt quá 1000 ký tự.")]
    public string Reply { get; set; } = "";
}
