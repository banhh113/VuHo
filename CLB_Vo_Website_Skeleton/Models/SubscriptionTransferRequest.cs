using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;

namespace CLBVo.Models;

public enum SubscriptionTransferStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public class SubscriptionTransferRequest
{
    public long Id { get; set; }

    public int SubscriptionId { get; set; }
    public MemberSubscription? Subscription { get; set; }

    public int? FromMemberId { get; set; }
    public Member? FromMember { get; set; }

    public int? ToMemberId { get; set; }
    public Member? ToMember { get; set; }

    [Required, MaxLength(150)]
    public string FromMemberName { get; set; } = "";

    [Required, MaxLength(150)]
    public string ToMemberName { get; set; } = "";

    [Required, MaxLength(20)]
    public string ToMemberPhone { get; set; } = "";

    [Required, MaxLength(500)]
    public string Reason { get; set; } = "";

    public SubscriptionTransferStatus Status { get; set; } = SubscriptionTransferStatus.Pending;
    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();

    [MaxLength(450)]
    public string? ReviewedByUserId { get; set; }

    [MaxLength(150)]
    public string? ReviewedByName { get; set; }

    public DateTime? ReviewedAt { get; set; }

    [MaxLength(1000)]
    public string? AdminNote { get; set; }
}
