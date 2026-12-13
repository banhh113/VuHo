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

    // Lớp võ sinh thuộc ở thời điểm điểm danh (chỉ để thống kê theo lớp, không đổi quy tắc trừ buổi)
    public int? ClassId { get; set; }
    public ClassSchedule? ClassSchedule { get; set; }

    public DateTime CheckInTime { get; set; } = TimeHelper.NowVN();
    public string? Note { get; set; }
}