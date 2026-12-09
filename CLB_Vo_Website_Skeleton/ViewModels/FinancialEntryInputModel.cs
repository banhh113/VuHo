using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;
using CLBVo.Models;

namespace CLBVo.ViewModels;

public class FinancialEntryInputModel
{
    [Required]
    public FinancialEntryType Type { get; set; } = FinancialEntryType.Expense;

    [Required, StringLength(80, MinimumLength = 2)]
    public string Category { get; set; } = "";

    [Required, StringLength(500, MinimumLength = 3)]
    public string Title { get; set; } = "";

    [StringLength(2000)]
    public string? Description { get; set; }

    [Range(typeof(decimal), "1", "999999999999999")]
    public decimal Amount { get; set; }

    [Required]
    public DateTime OccurredAt { get; set; } = TimeHelper.NowVN();
}
