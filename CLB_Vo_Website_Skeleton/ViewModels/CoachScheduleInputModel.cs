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
        var dayNames = Enum.GetNames<DayOfWeek>();
        if (!Enum.IsDefined(typeof(DayOfWeek), DayOfWeek) || !dayNames.Contains(DayOfWeek.ToString()))
        {
            yield return new ValidationResult("Vui lòng chọn ngày hợp lệ", new[] { nameof(DayOfWeek) });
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
