using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

/// <summary>
/// Ngoại lệ lịch theo từng tháng của một lớp: tháng này (MonthStart = ngày 1) không
/// dùng mẫu ngày hằng tháng của lớp mà dùng đúng <see cref="DayPattern"/> đã lưu.
/// Dùng để: nghỉ một ngày (bỏ ngày đó khỏi tháng này), thêm buổi đột xuất (thêm ngày
/// chỉ ở tháng này), hoặc đặt giống nhau cho N tháng khi tạo/sửa. Tháng không có bản
/// ghi ở đây thì lớp học theo mẫu hằng tháng (ClassSchedule.MonthDayPattern).
/// </summary>
public class ClassScheduleMonthOverride
{
    public int Id { get; set; }

    public int ClassScheduleId { get; set; }
    public ClassSchedule? ClassSchedule { get; set; }

    /// <summary>Ngày 1 của tháng áp dụng ngoại lệ (đã chuẩn hoá về ngày 1).</summary>
    public DateTime MonthStart { get; set; }

    /// <summary>Ngày học trong tháng, dạng "3,7,10,19" (rỗng = cả tháng nghỉ).</summary>
    [MaxLength(200)]
    public string DayPattern { get; set; } = "";
}
