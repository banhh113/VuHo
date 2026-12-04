using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public class ProgressNoteInputModel
{
    public int MemberId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập nội dung nhận xét.")]
    [StringLength(1000, ErrorMessage = "Nhận xét không được vượt quá 1000 ký tự.")]
    public string Note { get; set; } = "";

    [StringLength(100, ErrorMessage = "Trình độ không được vượt quá 100 ký tự.")]
    public string? NewLevel { get; set; }
}
