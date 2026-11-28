using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public class ClassSchedule
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên lớp")]
    [MaxLength(200)]
    public string Name { get; set; } = "";

    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    [MaxLength(150)]
    public string CoachName { get; set; } = "";

    public int? Capacity { get; set; }
    public bool IsActive { get; set; } = true;
}