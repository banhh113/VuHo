using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CLBVo.Models;

public enum DiscountType
{
    Percentage = 0,
    FixedAmount = 1
}

public enum DiscountRedemptionStatus
{
    Reserved = 0,
    Redeemed = 1,
    Released = 2
}

public class DiscountCode
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string Code { get; set; } = "";

    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    public DiscountType Type { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    [Range(1, 999999999999999)]
    public decimal Value { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    public decimal? MinimumOrderAmount { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    public decimal? MaximumDiscountAmount { get; set; }

    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public int? TotalRedemptionLimit { get; set; }
    public int? PerMemberRedemptionLimit { get; set; }
    public bool IsActive { get; set; } = true;

    [Required, MaxLength(450)]
    public string CreatedByUserId { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public ICollection<DiscountRedemption> Redemptions { get; set; } = new List<DiscountRedemption>();
}

public class DiscountRedemption
{
    public long Id { get; set; }

    public int DiscountCodeId { get; set; }
    public DiscountCode? DiscountCode { get; set; }

    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int? MemberId { get; set; }
    public Member? Member { get; set; }

    [Required, MaxLength(450)]
    public string RedeemedByUserId { get; set; } = "";

    [Required, MaxLength(40)]
    public string CodeSnapshot { get; set; } = "";

    [Column(TypeName = "decimal(18,0)")]
    public decimal DiscountAmount { get; set; }

    public DiscountRedemptionStatus Status { get; set; } = DiscountRedemptionStatus.Reserved;
    public DateTime ReservedAt { get; set; }
    public DateTime? RedeemedAt { get; set; }
    public DateTime? ReversedAt { get; set; }
}
