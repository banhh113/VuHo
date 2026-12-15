using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace CLBVo.ViewModels.AdminClasses;

public static class ClassStatus
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string Ended = "Ended";
    public static string Label(string? s) => s switch
    {
        Suspended => "Tạm ngưng",
        Ended => "Đã kết thúc",
        _ => "Đang hoạt động"
    };
}

public static class ClassDiscipline
{
    // Bộ môn CLB hỗ trợ — khớp dữ liệu TrainingPackage.Category hiện có
    public static readonly string[] All = { "Boxing", "Kickboxing", "Võ thuật cổ truyền", "MMA", "Võ cổ truyền", "Fitness" };

    public static IEnumerable<SelectListItem> Options(string? selected = null) =>
        All.Select(d => new SelectListItem { Value = d, Text = d, Selected = string.Equals(d, selected, StringComparison.OrdinalIgnoreCase) });
}

public sealed class ClassDashboardViewModel
{
    public int TotalClasses { get; set; }
    public int ActiveClasses { get; set; }
    public int SuspendedClasses { get; set; }
    public int EndedClasses { get; set; }
    public int EnrolledMembers { get; set; }
    public int ClassesWithSeats { get; set; }
    public int FullClasses { get; set; }
    public int UnenrolledMembers { get; set; }

    public List<ClassListItemViewModel> RecentClasses { get; set; } = new();
    public List<ClassListItemViewModel> UpcomingClasses { get; set; } = new();
    public List<(string Label, int Count)> MembersPerClass { get; set; } = new();
    public List<(string Label, int Count)> ClassesPerDiscipline { get; set; } = new();
}

public sealed class ClassListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? ClassCode { get; set; }
    public string? Discipline { get; set; }
    public string? CoachName { get; set; }
    public string? CoachUserId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? LocationName { get; set; }
    public int? Capacity { get; set; }
    public int EnrolledCount { get; set; }
    public string Status { get; set; } = ClassStatus.Active;
    public bool IsActive { get; set; }

    public static string DayLabel(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "Thứ 2", DayOfWeek.Tuesday => "Thứ 3", DayOfWeek.Wednesday => "Thứ 4",
        DayOfWeek.Thursday => "Thứ 5", DayOfWeek.Friday => "Thứ 6", DayOfWeek.Saturday => "Thứ 7",
        _ => "Chủ nhật"
    };
    public string DayLabelText => DayLabel(DayOfWeek);
    public int SeatsLeft => Capacity.HasValue ? Math.Max(0, Capacity.Value - EnrolledCount) : int.MaxValue;
    public bool IsFull => Capacity.HasValue && EnrolledCount >= Capacity.Value;
    public int FillPercent => Capacity is > 0 ? (int)Math.Round(EnrolledCount * 100.0 / Capacity.Value) : 0;
    public string StatusLabel => ClassStatus.Label(Status);
    public string? MonthDayPattern { get; set; }
    public string ScheduleLabel => !string.IsNullOrWhiteSpace(MonthDayPattern)
        ? $"Ngày {MonthDayPattern.Replace(",", ", ")} hằng tháng · {StartTime:hh\\:mm}–{EndTime:hh\\:mm}"
        : $"{DayLabelText} · {StartTime:hh\\:mm}–{EndTime:hh\\:mm}";
    public string CapacityLabel => Capacity.HasValue ? $"{EnrolledCount}/{Capacity.Value}" : EnrolledCount.ToString();
}

public sealed class ClassInputViewModel : IValidatableObject
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên lớp.")]
    [StringLength(200)]
    public string Name { get; set; } = "";

    [StringLength(50)]
    [Display(Name = "Mã lớp")]
    public string? ClassCode { get; set; }

    [StringLength(100)]
    public string? Discipline { get; set; }

    /// <summary>Mẫu ngày hằng tháng (lưới chọn ngày 1–31) — lặp lại mỗi tháng theo cùng số ngày.
    /// Lớp cũ chưa có mẫu: khi first bind form hiển thị ngày trong tháng suy từ DayOfWeek.</summary>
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
    public TimeSpan EndTime { get; set; } = new(19, 30, 0);

    [StringLength(200)]
    public string? CoachName { get; set; }

    public string? CoachUserId { get; set; }
    public int? ClubLocationId { get; set; }

    [Range(1, 500, ErrorMessage = "Sĩ số tối đa phải từ 1 đến 500.")]
    public int? Capacity { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = ClassStatus.Active;

    public bool IsActive { get; set; } = true;

    public List<SelectListItem> DisciplineOptions { get; set; } = new();
    public List<SelectListItem> CoachOptions { get; set; } = new();
    public List<SelectListItem> LocationOptions { get; set; } = new();
    public List<SelectListItem> DayOptions { get; set; } = new();
    public List<SelectListItem> StatusOptions { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SelectedDays == null || SelectedDays.Count == 0)
            yield return new ValidationResult("Vui lòng tích chọn ít nhất một ngày trong tháng", new[] { nameof(SelectedDays) });
        else if (SelectedDays.Any(d => d is < 1 or > 31))
            yield return new ValidationResult("Ngày trong tháng phải từ 1 đến 31", new[] { nameof(SelectedDays) });

        if (PickerMonth is < 1 or > 12 || PickerYear is < 2000 or > 2100)
            yield return new ValidationResult("Tháng không hợp lệ", new[] { nameof(PickerMonth) });
    }
}

/// <summary>Chỉnh ngoại lệ lịch của MỘT tháng (nghỉ ngày / thêm buổi đột xuất ở tháng đó).</summary>
public sealed class ClassMonthOverrideInputModel
{
    public int OverrideYear { get; set; } = DateTime.Today.Year;
    public int OverrideMonth { get; set; } = DateTime.Today.Month;
    public List<int> OverrideDays { get; set; } = new();
    /// <summary>Áp dụng tập ngày này cho các tháng khác giống nhau (mặc định 3 tháng quanh tháng đang sửa).</summary>
    public bool ApplyToOtherMonths { get; set; } = true;
    /// <summary>Xoá ngoại lệ của tháng đang xét (trở về mẫu hằng tháng).</summary>
    public bool ClearOverride { get; set; }
}

/// <summary>Áp dụng ngoại lệ tháng vào DbContext — dùng chung AdminClasses + AdminCoachSchedules.</summary>
public static class ClassMonthOverrideApplier
{
    /// <summary>
    /// Khi <paramref name="applyToOtherMonths"/>: ghi ngoại lệ cho tháng đang sửa và tối đa
    /// 2 tháng liên tiếp quanh nó (tổng tối đa 3 tháng). Khi không tích: chỉ tháng đang sửa
    /// (các tháng khác giữ nguyên mẫu/ngoại lệ cũ). Tập ngày rỗng = tháng nghỉ hoàn toàn.
    /// </summary>
    public static void Apply(
        AppDbContext db, int classId, int anchorYear, int anchorMonth,
        IEnumerable<int> days, bool applyToOtherMonths)
    {
        var pattern = ClassScheduleDates.FormatPattern(days);
        var anchor = new DateTime(anchorYear, anchorMonth, 1);
        var months = applyToOtherMonths
            ? new[] { anchor.AddMonths(-1), anchor, anchor.AddMonths(1) }
            : new[] { anchor };

        foreach (var monthStart in months)
        {
            var existing = db.ClassScheduleMonthOverrides
                .FirstOrDefault(o => o.ClassScheduleId == classId && o.MonthStart == monthStart);
            if (existing == null)
            {
                db.ClassScheduleMonthOverrides.Add(new ClassScheduleMonthOverride
                {
                    ClassScheduleId = classId,
                    MonthStart = monthStart,
                    DayPattern = pattern
                });
            }
            else
            {
                existing.DayPattern = pattern;
            }
        }
    }

    public static void Clear(AppDbContext db, int classId, DateTime monthStart)
    {
        var normalized = new DateTime(monthStart.Year, monthStart.Month, 1);
        var existing = db.ClassScheduleMonthOverrides
            .FirstOrDefault(o => o.ClassScheduleId == classId && o.MonthStart == normalized);
        if (existing != null) db.ClassScheduleMonthOverrides.Remove(existing);
    }
}

public sealed class ClassDetailViewModel
{
    public ClassListItemViewModel Class { get; set; } = new();
    public string? CoachDisplayName { get; set; }
    public string? LocationAddress { get; set; }
    public PagedList<ClassMemberRowViewModel> Members { get; set; } = null!;
    public int AttendanceThisMonth { get; set; }
    public List<ClassHistoryRowViewModel> RecentHistory { get; set; } = new();
    public List<SelectListItem> TransferTargetOptions { get; set; } = new();
    public string? Search { get; set; }
    public string? Sort { get; set; }
}

public sealed class ClassMemberRowViewModel
{
    public int MemberId { get; set; }
    public string FullName { get; set; } = "";
    public string? MemberCode { get; set; }
    public string? Phone { get; set; }
    public string? AvatarUrl { get; set; }
    public DateTime EnrolledAt { get; set; }
    public string Status { get; set; } = "Active";
    public int AttendanceCount { get; set; }
    public int EnrollmentId { get; set; }
}

public sealed class ClassHistoryRowViewModel
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public string MemberName { get; set; } = "";
    public string? FromClassName { get; set; }
    public string? ToClassName { get; set; }
    public string Action { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }

    public string ActionLabel => Action switch
    {
        "Transferred" => "Chuyển lớp",
        "Removed" => "Gỡ khỏi lớp",
        _ => "Xếp lớp"
    };
}

public sealed class AssignMembersViewModel
{
    public int ClassId { get; set; }
    public string ClassName { get; set; } = "";
    public string? ClassCode { get; set; }
    public int EnrolledCount { get; set; }
    public int? Capacity { get; set; }
    public string Status { get; set; } = ClassStatus.Active;
    public string? Search { get; set; }
    public string? MemberStatus { get; set; }
    public string? PackageCategory { get; set; }
    public PagedList<AssignableMemberRowViewModel> Candidates { get; set; } = null!;
    public List<SelectListItem> PackageOptions { get; set; } = new();
    public int SeatsLeft => Capacity.HasValue ? Math.Max(0, Capacity.Value - EnrolledCount) : int.MaxValue;
    public bool IsFull => Capacity.HasValue && EnrolledCount >= Capacity.Value;
}

public sealed class AssignableMemberRowViewModel
{
    public int MemberId { get; set; }
    public string FullName { get; set; } = "";
    public string? MemberCode { get; set; }
    public string? Phone { get; set; }
    public string? AvatarUrl { get; set; }
    public string MembershipStatus { get; set; } = "";
    public bool HasActivePackage { get; set; }
    public string? CurrentPackageName { get; set; }
    public DateTime? PackageExpiresAt { get; set; }
    public string? CurrentClassName { get; set; }
    public bool IsInThisClass { get; set; }
}
