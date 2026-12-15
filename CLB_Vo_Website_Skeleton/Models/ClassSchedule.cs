using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public class ClassSchedule
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên lớp")]
    [MaxLength(200)]
    public string Name { get; set; } = "";

    public DayOfWeek DayOfWeek { get; set; }

    /// <summary>Ngày bắt đầu áp dụng lịch (bắt buộc ở form AdminCoachSchedules).
    /// Ngày cụ thể; DayOfWeek luôn đồng bộ từ trường này khi lưu qua form đó.
    /// Lớp tạo qua AdminClasses có thể null (lịch lặp theo thứ như cũ).</summary>
    public DateTime? StartDate { get; set; }

    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    [MaxLength(150)]
    public string CoachName { get; set; } = "";

    public int? Capacity { get; set; }
    public bool IsActive { get; set; } = true;

    // --- Mở rộng quản lý lớp võ sinh (AddClassEnrollmentManagement) ---
    /// <summary>Mã lớp duy nhất, vd VH-BOX-01. Null với lớp cũ chưa đặt mã.</summary>
    [MaxLength(50)]
    public string? ClassCode { get; set; }

    /// <summary>Bộ môn: Boxing, Kickboxing hoặc bộ môn CLB đang hỗ trợ.</summary>
    [MaxLength(100)]
    public string? Discipline { get; set; }

    /// <summary>Cơ sở tập (ClubLocation.Id). Null = chưa gán cơ sở.</summary>
    public int? ClubLocationId { get; set; }
    public ClubLocation? ClubLocation { get; set; }

    /// <summary>Id tài khoản HLV phụ trách (IdentityUser). CoachName giữ nguyên để tương thích dữ liệu cũ.</summary>
    [MaxLength(450)]
    public string? CoachUserId { get; set; }

    /// <summary>Active / Suspended / Ended. Đồng bộ IsActive khi lưu qua AdminClasses.</summary>
    [MaxLength(30)]
    public string Status { get; set; } = "Active";

    public List<ClassEnrollment> Enrollments { get; set; } = new();
}