using CLBVo.Helpers;

namespace CLBVo.Models;

public enum BookingStatus
{
    Booked = 0,
    Cancelled = 1,
    Attended = 2,
    NoShow = 3
}

public class ClassBooking
{
    public int Id { get; set; }

    public int ScheduleId { get; set; }
    public ClassSchedule? Schedule { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    public DateTime BookingDate { get; set; } = TimeHelper.NowVN().Date;
    public BookingStatus Status { get; set; } = BookingStatus.Booked;
    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();
}