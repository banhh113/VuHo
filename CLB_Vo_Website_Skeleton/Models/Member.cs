using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CLBVo.Helpers;

namespace CLBVo.Models;

public class Member : IValidatableObject
{
    public int Id { get; set; }

    public string? UserId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [MaxLength(150)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng chọn vai trò")]
    [MaxLength(100)]
    public string Role { get; set; } = "";

    [MaxLength(50)]
    public string? Category { get; set; }

    [MaxLength(20)]
    [RegularExpression(@"^(|(0|\+84)(\s*\d){9})$", ErrorMessage = "Số điện thoại không đúng định dạng Việt Nam.")]
    public string? Phone { get; set; }

    [DataType(DataType.Date)]
    public DateTime? DateOfBirth { get; set; }

    [DataType(DataType.Date)]
    public DateTime? JoinDate { get; set; }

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
    [JsonIgnore]
    public string? HealthNote { get; set; }

    public string? AvatarUrl { get; set; }

    public string? Description { get; set; } = "";

    [MaxLength(50)]
    public string? Level { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsPublic { get; set; } = true;

    public DateTime? DeletedAt { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Gender))
            yield return new ValidationResult("Vui lòng chọn Nam hoặc Nữ.", new[] { nameof(Gender) });

        if (DateOfBirth.HasValue && DateOfBirth.Value.Date > TimeHelper.NowVN().Date)
        {
            yield return new ValidationResult("Ngày sinh không thể ở tương lai.", new[] { nameof(DateOfBirth) });
        }

        if (DateOfBirth.HasValue && DateOfBirth.Value.Date > TimeHelper.NowVN().Date.AddYears(-18))
        {
            if (string.IsNullOrWhiteSpace(GuardianName))
                yield return new ValidationResult("Vui lòng nhập họ tên người giám hộ đối với hội viên dưới 18 tuổi.", new[] { nameof(GuardianName) });
            if (string.IsNullOrWhiteSpace(GuardianPhone))
                yield return new ValidationResult("Vui lòng nhập số điện thoại người giám hộ đối với hội viên dưới 18 tuổi.", new[] { nameof(GuardianPhone) });
        }
    }
}