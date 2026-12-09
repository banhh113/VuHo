using CLBVo.Models;

namespace CLBVo.ViewModels;

public sealed class FinancialLedgerRowViewModel
{
    public DateTime Date { get; set; }
    public FinancialEntryType Type { get; set; }
    public string Source { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? ReceiptUrl { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "";
    public string? CreatedBy { get; set; }
    public long? EntryId { get; set; }
    public string? SourceUrl { get; set; }
}

public sealed class FinancialIndexViewModel
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public bool IsAdmin { get; set; }
    public decimal IncomeTotal { get; set; }
    public decimal ApprovedExpenseTotal { get; set; }
    public decimal PendingExpenseTotal { get; set; }
    public List<FinancialCategoryTotal> ExpenseByCategory { get; set; } = new();
    public List<FinancialTrendPoint> Trend { get; set; } = new();
    public List<FinancialLedgerRowViewModel> Rows { get; set; } = new();
    public string? Keyword { get; set; }
}

public sealed record FinancialCategoryTotal(string Category, decimal Amount);
public sealed record FinancialTrendPoint(DateTime Date, decimal Income, decimal Expense);
