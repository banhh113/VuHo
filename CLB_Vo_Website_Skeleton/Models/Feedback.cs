using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;

namespace CLBVo.Models;

public class Feedback
{
    public int Id { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    public int? ScheduleId { get; set; } 
    public ClassSchedule? Schedule { get; set; }

    public string? CoachName { get; set; }

    [Range(1, 5, ErrorMessage = "Điểm đánh giá từ 1 đến 5 sao")]
    public int Rating { get; set; }

    [MaxLength(1000)]
    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();

    // Phản hồi từ Admin/QL
    [MaxLength(1000)]
    public string? Reply { get; set; }
    public string? RepliedBy { get; set; }
    public DateTime? RepliedAt { get; set; }
}