using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;
using CLBVo.Models;

namespace CLBVo.ViewModels;

public class MemberProfileInputModel : IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [MaxLength(150, ErrorMessage = "Họ tên không vượt quá 150 ký tự.")]
    public string FullName { get; set; } = "";

    [MaxLength(20)]
    [RegularExpression(@"^(|(0|\+84)(\s*\d){9})$", ErrorMessage = "Số điện thoại không đúng định dạng Việt Nam.")]
    public string? Phone { get; set; }

    [DataType(DataType.Date)]
    public DateTime? DateOfBirth { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn giới tính.")]
    [MaxLength(30)]
    [RegularExpression("^(Nam|Nữ)$", ErrorMessage = "Vui lòng chọn Nam hoặc Nữ.")]
    public string? Gender { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(150)]
    public string? GuardianName { get; set; }

    [MaxLength(20)]
    [RegularExpression(@"^(|(0|\+84)(\s*\d){9})$", ErrorMessage = "Số điện thoại người giám hộ không đúng định dạng.")]
    public string? GuardianPhone { get; set; }

    [MaxLength(150)]
    public string? EmergencyContactName { get; set; }

    [MaxLength(20)]
    [RegularExpression(@"^(|(0|\+84)(\s*\d){9})$", ErrorMessage = "Số điện thoại liên hệ khẩn cấp không đúng định dạng.")]
    public string? EmergencyContactPhone { get; set; }

    [MaxLength(2000)]
    public string? HealthNote { get; set; }

    public bool AcceptHealthDataProcessing { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(HealthNote) && !AcceptHealthDataProcessing)
            yield return new ValidationResult("Vui lòng đồng ý xử lý thông tin sức khỏe hoặc xóa nội dung đã nhập.", new[] { nameof(AcceptHealthDataProcessing) });

        if (!DateOfBirth.HasValue)
            yield break;

        var dateOfBirth = DateOfBirth.Value.Date;
        var today = TimeHelper.NowVN().Date;
        if (dateOfBirth > today)
            yield return new ValidationResult("Ngày sinh không thể ở tương lai.", new[] { nameof(DateOfBirth) });

        if (dateOfBirth > today.AddYears(-18))
        {
            if (string.IsNullOrWhiteSpace(GuardianName))
                yield return new ValidationResult("Vui lòng nhập họ tên người giám hộ đối với hội viên dưới 18 tuổi.", new[] { nameof(GuardianName) });
            if (string.IsNullOrWhiteSpace(GuardianPhone))
                yield return new ValidationResult("Vui lòng nhập số điện thoại người giám hộ đối với hội viên dưới 18 tuổi.", new[] { nameof(GuardianPhone) });
        }
    }

    public static MemberProfileInputModel FromMember(Member member) => new()
    {
        FullName = member.FullName,
        Phone = member.Phone,
        DateOfBirth = member.DateOfBirth,
        Gender = member.Gender,
        Address = member.Address,
        GuardianName = member.GuardianName,
        GuardianPhone = member.GuardianPhone,
        EmergencyContactName = member.EmergencyContactName,
        EmergencyContactPhone = member.EmergencyContactPhone,
        HealthNote = member.HealthNote
    };
}
