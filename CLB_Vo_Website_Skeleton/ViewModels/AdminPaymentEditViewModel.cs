using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CLBVo.ViewModels;

public class AdminPaymentEditViewModel
{
    public int Id { get; set; }

    public int? MemberId { get; set; }
    public int? PackageId { get; set; }
    public int? LinkedOrderId { get; set; }

    [Required, StringLength(150)]
    public string MemberName { get; set; } = "";

    [Required, StringLength(200)]
    public string PackageName { get; set; } = "";

    [Range(typeof(decimal), "0", "999999999999999999", ErrorMessage = "Số tiền không hợp lệ.")]
    public decimal Amount { get; set; }

    [Required, StringLength(20)]
    public string ReferenceCode { get; set; } = "";

    [Required, StringLength(20)]
    public string BankCode { get; set; } = "";

    [Required, StringLength(100)]
    public string BankName { get; set; } = "";

    [Required, StringLength(50)]
    public string AccountNumber { get; set; } = "";

    [Required, StringLength(150)]
    public string AccountName { get; set; } = "";

    [StringLength(1000)]
    public string? QrImageUrl { get; set; }

    public DateTime? SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }

    [StringLength(500)]
    public string? AdminNote { get; set; }

    public string Status { get; set; } = "";
    public bool IsConfirmed { get; set; }
    public string? RefundReason { get; set; }
    public DateTime? RefundRequestedAt { get; set; }
    public DateTime? RefundReviewedAt { get; set; }
    public string? RefundReviewedByName { get; set; }
    public List<SelectListItem> Members { get; set; } = new();
    public List<SelectListItem> Packages { get; set; } = new();
    public List<SelectListItem> Orders { get; set; } = new();
}
