using CLBVo.Helpers;

namespace CLBVo.Models;

public class AttendanceRecord
{
    public int Id { get; set; }
    
    public int MemberId { get; set; }
    public Member? Member { get; set; }

    public int? BookingId { get; set; }
    public ClassBooking? Booking { get; set; }

    public DateTime CheckInTime { get; set; } = TimeHelper.NowVN();
    public string? Note { get; set; }
}