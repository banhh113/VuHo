using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CLBVo.Helpers;

namespace CLBVo.Models;

public enum PackagePaymentStatus
{
    AwaitingTransfer = 0,
    AwaitingReview = 1,
    Confirmed = 2,
    Rejected = 3,
    RefundRequested = 4,
    Refunded = 5
}

public class PackagePayment
{
    public int Id { get; set; }

    public int? MemberId { get; set; }
    public Member? Member { get; set; }

    public int? PackageId { get; set; }
    public TrainingPackage? Package { get; set; }

    public int? LinkedOrderId { get; set; }
    public Order? LinkedOrder { get; set; }

    [Required]
    [MaxLength(150)]
    public string MemberName { get; set; } = "";

    [Required]
    [MaxLength(200)]
    public string PackageName { get; set; } = "";

    [Column(TypeName = "decimal(18,0)")]
    public decimal Amount { get; set; }

    [Required]
    [MaxLength(20)]
    public string ReferenceCode { get; set; } = "";

    [Required]
    [MaxLength(20)]
    public string BankCode { get; set; } = "";

    [Required]
    [MaxLength(100)]
    public string BankName { get; set; } = "";

    [Required]
    [MaxLength(50)]
    public string AccountNumber { get; set; } = "";

    [Required]
    [MaxLength(150)]
    public string AccountName { get; set; } = "";

    [MaxLength(1000)]
    public string? QrImageUrl { get; set; }

    public PackagePaymentStatus Status { get; set; } = PackagePaymentStatus.AwaitingTransfer;

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();

    public DateTime? SubmittedAt { get; set; }

    public DateTime? ReviewedAt { get; set; }

    [MaxLength(500)]
    public string? AdminNote { get; set; }

    [MaxLength(500)]
    public string? RefundReason { get; set; }
    public DateTime? RefundRequestedAt { get; set; }
    public DateTime? RefundReviewedAt { get; set; }
    [MaxLength(450)]
    public string? RefundReviewedByUserId { get; set; }
    [MaxLength(150)]
    public string? RefundReviewedByName { get; set; }
}
