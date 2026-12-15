using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels;

public sealed class CoachScheduleInputModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên lớp")]
    [StringLength(200, ErrorMessage = "Tên lớp không được vượt quá 200 ký tự")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng chọn ngày bắt đầu lịch")]
    [DataType(DataType.Date)]
    public DateTime? StartDate { get; set; }

    /// <summary>Mẫu ngày hằng tháng (lưới chọn ngày 1–31). Bắt buộc chọn ít nhất 1 ngày.</summary>
    public List<int> SelectedDays { get; set; } = new();

    /// <summary>Tháng trên lưới chọn ngày (xem trước) — chỉ để hiển thị lại form khi lỗi.</summary>
    public int PickerYear { get; set; } = DateTime.Today.Year;
    public int PickerMonth { get; set; } = DateTime.Today.Month;

    /// <summary>"Đặt cho các tháng khác giống nhau" (mặc định tích, phạm vi 3 tháng quanh tháng đang sửa).</summary>
    public bool ApplyToOtherMonths { get; set; } = true;

    // Giữ tương thích dữ liệu cũ (thứ hiển thị); không còn là dữ liệu nhập chính.
    [EnumDataType(typeof(DayOfWeek), ErrorMessage = "Vui lòng chọn ngày hợp lệ")]
    public DayOfWeek DayOfWeek { get; set; } = DayOfWeek.Monday;

    [DataType(DataType.Time)]
    public TimeSpan StartTime { get; set; } = TimeSpan.FromHours(18);

    [DataType(DataType.Time)]
    public TimeSpan EndTime { get; set; } = TimeSpan.FromHours(19.5);

    [Required(ErrorMessage = "Vui lòng chọn HLV")]
    public string CoachUserId { get; set; } = "";

    [Range(1, 500, ErrorMessage = "Sĩ số tối đa phải từ 1 đến 500")]
    public int? Capacity { get; set; }

    public bool IsActive { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SelectedDays == null || SelectedDays.Count == 0)
        {
            yield return new ValidationResult("Vui lòng tích chọn ít nhất một ngày trong tháng", new[] { nameof(SelectedDays) });
        }
        else if (SelectedDays.Any(d => d is < 1 or > 31))
        {
            yield return new ValidationResult("Ngày trong tháng phải từ 1 đến 31", new[] { nameof(SelectedDays) });
        }

        if (PickerMonth is < 1 or > 12 || PickerYear is < 2000 or > 2100)
        {
            yield return new ValidationResult("Tháng không hợp lệ", new[] { nameof(PickerMonth) });
        }

        var dayLength = TimeSpan.FromDays(1);
        if (StartTime < TimeSpan.Zero || StartTime >= dayLength)
        {
            yield return new ValidationResult("Giờ bắt đầu không hợp lệ", new[] { nameof(StartTime) });
        }

        if (EndTime <= TimeSpan.Zero || EndTime >= dayLength)
        {
            yield return new ValidationResult("Giờ kết thúc không hợp lệ", new[] { nameof(EndTime) });
        }

        if (EndTime <= StartTime)
        {
            yield return new ValidationResult("Giờ kết thúc phải sau giờ bắt đầu", new[] { nameof(EndTime) });
        }
    }
}
