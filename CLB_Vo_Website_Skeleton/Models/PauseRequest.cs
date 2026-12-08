using CLBVo.Helpers;
using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public enum PauseStatus
{
    Pending = 0,   // Chờ duyệt
    Approved = 1,  // Đã duyệt
    Rejected = 2   // Từ chối
}

public class PauseRequest
{
    public int Id { get; set; }

    public int? MemberId { get; set; }
    public Member? Member { get; set; }

    public int MemberSubscriptionId { get; set; }
    public MemberSubscription? MemberSubscription { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = "";

    public PauseStatus Status { get; set; } = PauseStatus.Pending;
    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();

    public string? AdminNote { get; set; }
}
