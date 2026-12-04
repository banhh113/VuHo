using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class MemberFeedbackInputModel
{
    [Range(1, 5, ErrorMessage = "Điểm đánh giá từ 1 đến 5 sao.")]
    public int Rating { get; set; }

    [StringLength(1000, ErrorMessage = "Nhận xét không được vượt quá 1000 ký tự.")]
    public string? Comment { get; set; }

    [StringLength(100, ErrorMessage = "Tên HLV không được vượt quá 100 ký tự.")]
    public string? CoachName { get; set; }
}
