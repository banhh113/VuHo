namespace CLBVo.ViewModels;

/// <summary>
/// Trạng thái của lưới chọn nhiều ngày trong tháng (Views/Shared/_ClassDayPicker).
/// FieldPrefix phân biệt nhiều picker trên cùng form (vd "Pattern" / "Override").
/// </summary>
public sealed class MonthDayPickerViewModel
{
    public int Year { get; set; } = DateTime.Today.Year;
    public int Month { get; set; } = DateTime.Today.Month;
    public List<int> SelectedDays { get; set; } = new();
    public string FieldPrefix { get; set; } = "Days";
    /// <summary>Mặc định tích sẵn: khi lưu áp dụng tập ngày cho 3 tháng quanh tháng đang sửa.</summary>
    public bool ApplyToOtherMonths { get; set; } = true;
}
