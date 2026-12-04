using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace CLBVo.ViewModels;

public class PauseRequestInputModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Gói tập không hợp lệ.")]
    public int SubscriptionId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn ngày bắt đầu.")]
    [DateOnOrAfterToday(ErrorMessage = "Ngày bắt đầu không được trước hôm nay.")]
    public DateTime StartDate { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn ngày kết thúc.")]
    [DateOnOrAfterProperty(nameof(StartDate), ErrorMessage = "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.")]
    [DateOnOrAfterToday(ErrorMessage = "Ngày kết thúc không được trước hôm nay.")]
    public DateTime EndDate { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập lý do bảo lưu.")]
    [StringLength(500, ErrorMessage = "Lý do không được vượt quá 500 ký tự.")]
    public string Reason { get; set; } = "";
}

public sealed class DateOnOrAfterTodayAttribute : ValidationAttribute, IClientModelValidator
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        return value is DateTime date && date.Date >= TimeHelper.NowVN().Date
            ? ValidationResult.Success
            : new ValidationResult(ErrorMessage);
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes["data-val"] = "true";
        context.Attributes["data-val-dateonaftertoday"] = ErrorMessageString;
        context.Attributes["data-val-dateonaftertoday-min"] = TimeHelper.NowVN().Date.ToString("yyyy-MM-dd");
    }
}

public sealed class DateOnOrAfterPropertyAttribute(string otherProperty) : ValidationAttribute, IClientModelValidator
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var otherValue = validationContext.ObjectType.GetProperty(otherProperty)?.GetValue(validationContext.ObjectInstance);
        if (value is DateTime date && otherValue is DateTime otherDate && date.Date >= otherDate.Date)
            return ValidationResult.Success;

        return new ValidationResult(ErrorMessage);
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes["data-val"] = "true";
        context.Attributes["data-val-dateonafterproperty"] = ErrorMessageString;
        context.Attributes["data-val-dateonafterproperty-other"] = otherProperty;
    }
}
