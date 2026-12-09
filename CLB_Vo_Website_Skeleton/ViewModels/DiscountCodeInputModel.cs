using System.ComponentModel.DataAnnotations;
using CLBVo.Models;

namespace CLBVo.ViewModels;

public class DiscountCodeInputModel : IValidatableObject
{
    public int Id { get; set; }

    [Required, RegularExpression("^[A-Za-z0-9_-]{3,40}$", ErrorMessage = "Mã chỉ gồm chữ, số, gạch ngang hoặc gạch dưới (3–40 ký tự).")]
    public string Code { get; set; } = "";

    [Required, StringLength(200, MinimumLength = 3)]
    public string Name { get; set; } = "";

    public DiscountType Type { get; set; }

    [Range(typeof(decimal), "1", "999999999999999")]
    public decimal Value { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal? MinimumOrderAmount { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal? MaximumDiscountAmount { get; set; }

    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    [Range(1, int.MaxValue)]
    public int? TotalRedemptionLimit { get; set; }
    [Range(1, int.MaxValue)]
    public int? PerMemberRedemptionLimit { get; set; }
    public bool IsActive { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndsAt <= StartsAt)
            yield return new ValidationResult("Ngày kết thúc phải sau ngày bắt đầu.", new[] { nameof(EndsAt) });
        if (!Enum.IsDefined(Type))
            yield return new ValidationResult("Loại giảm giá không hợp lệ.", new[] { nameof(Type) });
        if (Type == DiscountType.Percentage && Value > 100)
            yield return new ValidationResult("Giảm theo phần trăm không được vượt quá 100%.", new[] { nameof(Value) });
    }

    public static DiscountCodeInputModel FromEntity(DiscountCode code) => new()
    {
        Id = code.Id,
        Code = code.Code,
        Name = code.Name,
        Type = code.Type,
        Value = code.Value,
        MinimumOrderAmount = code.MinimumOrderAmount,
        MaximumDiscountAmount = code.MaximumDiscountAmount,
        StartsAt = code.StartsAt,
        EndsAt = code.EndsAt,
        TotalRedemptionLimit = code.TotalRedemptionLimit,
        PerMemberRedemptionLimit = code.PerMemberRedemptionLimit,
        IsActive = code.IsActive
    };
}
