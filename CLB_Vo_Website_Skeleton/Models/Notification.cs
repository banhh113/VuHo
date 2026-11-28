using CLBVo.Helpers;
using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public class Notification
{
    public int Id { get; set; }

    // Nếu null: Gửi cho toàn bộ hệ thống (Global). Nếu có giá trị: Gửi riêng cho User này.
    public string? UserId { get; set; } 

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = "";

    [Required]
    [MaxLength(1000)]
    public string Body { get; set; } = "";

    [MaxLength(500)]
    public string? Url { get; set; } // Link để click vào xem chi tiết

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();
}