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
    /// Tháng của ngày này là tháng đầu tiên mẫu ngày hằng tháng có hiệu lực.
    /// Lớp tạo qua AdminClasses có thể null (mẫu áp dụng từ tháng hiện tại).</summary>
    public DateTime? StartDate { get; set; }

    /// <summary>Mẫu ngày học hằng tháng, vd "3,7,10,19" — lặp lại mỗi tháng.
    /// Rỗng/null = lớp cũ chưa chuyển sang lịch theo ngày (vẫn hiển thị theo DayOfWeek).
    /// Thứ luôn suy từ ngày cụ thể, không chọn thứ nữa (xem Helpers/ClassScheduleDates).</summary>
    [MaxLength(200)]
    public string? MonthDayPattern { get; set; }

    /// <summary>Ngoại lệ ngày học theo từng tháng (nghỉ lễ / thêm buổi đột xuất).</summary>
    public List<ClassScheduleMonthOverride> MonthOverrides { get; set; } = new();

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