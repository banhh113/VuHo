using CLBVo.Helpers;

namespace CLBVo.Models;

public class AttendanceRecord
{
    public int Id { get; set; }
    
    public int MemberId { get; set; }
    public Member? Member { get; set; }

    // Liên kết tới gói tập đang sử dụng để trừ buổi
    public int? MemberSubscriptionId { get; set; }
    public MemberSubscription? MemberSubscription { get; set; }

    public int? BookingId { get; set; }
    public ClassBooking? Booking { get; set; }

    public DateTime CheckInTime { get; set; } = TimeHelper.NowVN();
    public string? Note { get; set; }
}