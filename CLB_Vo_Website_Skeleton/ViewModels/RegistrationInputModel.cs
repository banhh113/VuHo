using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;

namespace CLBVo.ViewModels;

public class RegistrationInputModel : IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [MaxLength(150, ErrorMessage = "Họ tên không vượt quá 150 ký tự")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    // Regex chấp nhận khoảng trắng, sau khi bỏ khoảng trắng sẽ khớp ^(0|\+84)\d{9}$
    [RegularExpression(@"^(0|\+84)(\s*\d){9}$", ErrorMessage = "Số điện thoại không đúng định dạng Việt Nam")]
    public string Phone { get; set; } = "";

    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [MaxLength(150, ErrorMessage = "Email không vượt quá 150 ký tự")]
    public string? Email { get; set; }

    [Range(5, 80, ErrorMessage = "Độ tuổi phải từ 5 đến 80")]
    public int? Age { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập ngày sinh")]
    [DataType(DataType.Date)]
    public DateTime? DateOfBirth { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn giới tính")]
    [RegularExpression("^(Nam|Nữ)$", ErrorMessage = "Vui lòng chọn Nam hoặc Nữ")]
    public string Gender { get; set; } = "";

    [MaxLength(150)]
    public string? GuardianName { get; set; }

    [MaxLength(20)]
    [RegularExpression(@"^(0|\+84)(\s*\d){9}$", ErrorMessage = "Số điện thoại người giám hộ không đúng định dạng.")]
    public string? GuardianPhone { get; set; }

    public bool AcceptDataProcessing { get; set; }

    public bool AcceptWaiver { get; set; }

    public bool AcceptGuardianConsent { get; set; }

    [MaxLength(100, ErrorMessage = "Bộ môn không vượt quá 100 ký tự")]
    public string? PreferredMartialArt { get; set; }

    [MaxLength(150, ErrorMessage = "Cơ sở không vượt quá 150 ký tự")]
    public string? PreferredLocation { get; set; }

    [MaxLength(100, ErrorMessage = "Khung giờ không vượt quá 100 ký tự")]
    public string? PreferredTime { get; set; }
    
    [MaxLength(500, ErrorMessage = "Kinh nghiệm không vượt quá 500 ký tự")]
    public string? Experience { get; set; }

    [MaxLength(1000, ErrorMessage = "Lời nhắn không vượt quá 1000 ký tự")]
    public string? Message { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var today = TimeHelper.NowVN().Date;
        if (DateOfBirth.HasValue)
        {
            var dateOfBirth = DateOfBirth.Value.Date;
            if (dateOfBirth > today)
                yield return new ValidationResult("Ngày sinh không thể ở tương lai.", new[] { nameof(DateOfBirth) });
            else if (dateOfBirth < today.AddYears(-80))
                yield return new ValidationResult("Ngày sinh không hợp lệ.", new[] { nameof(DateOfBirth) });
            else if (dateOfBirth > today.AddYears(-5))
                yield return new ValidationResult("Người đăng ký phải từ 5 tuổi trở lên.", new[] { nameof(DateOfBirth) });

            if (dateOfBirth > today.AddYears(-18))
            {
                if (string.IsNullOrWhiteSpace(GuardianName))
                    yield return new ValidationResult("Vui lòng nhập họ tên người giám hộ đối với người đăng ký dưới 18 tuổi.", new[] { nameof(GuardianName) });
                if (string.IsNullOrWhiteSpace(GuardianPhone))
                    yield return new ValidationResult("Vui lòng nhập số điện thoại người giám hộ đối với người đăng ký dưới 18 tuổi.", new[] { nameof(GuardianPhone) });
                if (!AcceptGuardianConsent)
                    yield return new ValidationResult("Người giám hộ cần xác nhận đồng ý cho người chưa thành niên đăng ký.", new[] { nameof(AcceptGuardianConsent) });
            }
        }

        if (!AcceptDataProcessing)
            yield return new ValidationResult("Bạn cần đồng ý với Chính sách xử lý dữ liệu để gửi đăng ký.", new[] { nameof(AcceptDataProcessing) });
        if (!AcceptWaiver)
            yield return new ValidationResult("Bạn cần đồng ý với Điều khoản và miễn trừ trách nhiệm.", new[] { nameof(AcceptWaiver) });
    }
}