using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CLBVo.Models;

public enum FinancialEntryType
{
    Income = 0,
    Expense = 1
}

public enum FinancialEntryStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public class FinancialEntry
{
    public long Id { get; set; }

    public FinancialEntryType Type { get; set; }
    public FinancialEntryStatus Status { get; set; } = FinancialEntryStatus.Pending;

    [Required, MaxLength(80)]
    public string Category { get; set; } = "";

    [Required, MaxLength(500)]
    public string Title { get; set; } = "";

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    [Range(1, 999999999999999)]
    public decimal Amount { get; set; }

    public DateTime OccurredAt { get; set; }

    [MaxLength(500)]
    public string? ReceiptUrl { get; set; }

    [Required, MaxLength(450)]
    public string CreatedByUserId { get; set; } = "";

    [Required, MaxLength(150)]
    public string CreatedByName { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    [MaxLength(450)]
    public string? ReviewedByUserId { get; set; }

    [MaxLength(150)]
    public string? ReviewedByName { get; set; }

    public DateTime? ReviewedAt { get; set; }

    [MaxLength(1000)]
    public string? ReviewNote { get; set; }

    [Timestamp]
    public byte[]? RowVersion { get; set; }
}
