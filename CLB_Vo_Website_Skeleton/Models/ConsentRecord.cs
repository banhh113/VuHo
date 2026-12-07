using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CLBVo.Helpers;

namespace CLBVo.Models;

public static class ConsentTypes
{
    public const string DataProcessing = "DataProcessing";
    public const string Waiver = "Waiver";
    public const string Guardian = "Guardian";
}

public class ConsentRecord : IValidatableObject
{
    public long Id { get; set; }

    [Required, MaxLength(40)]
    [RegularExpression("^(DataProcessing|Waiver|Guardian)$")]
    public string ConsentType { get; set; } = "";

    [NotMapped]
    public string Type
    {
        get => ConsentType;
        set => ConsentType = value;
    }

    [Required, MaxLength(40)]
    public string PolicyVersion { get; set; } = "";

    public DateTime AcceptedAt { get; set; } = TimeHelper.NowVN();

    [Required, MaxLength(150)]
    public string AcceptedByName { get; set; } = "";

    [MaxLength(45)]
    public string? Ip { get; set; }

    [MaxLength(450)]
    public string? UserId { get; set; }

    public int? RegistrationId { get; set; }
    public Registration? Registration { get; set; }

    public int? MemberId { get; set; }
    public Member? Member { get; set; }

    public long? TransferredFromConsentRecordId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (RegistrationId.HasValue == MemberId.HasValue)
            yield return new ValidationResult("Mỗi bản ghi đồng ý phải liên kết với đúng một đăng ký hoặc hội viên.");
    }
}
