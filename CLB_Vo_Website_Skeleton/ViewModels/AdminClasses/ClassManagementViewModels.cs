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
    public string ScheduleLabel => $"{DayLabelText} · {StartTime:hh\\:mm}–{EndTime:hh\\:mm}";
    public string CapacityLabel => Capacity.HasValue ? $"{EnrolledCount}/{Capacity.Value}" : EnrolledCount.ToString();
}

public sealed class ClassInputViewModel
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
