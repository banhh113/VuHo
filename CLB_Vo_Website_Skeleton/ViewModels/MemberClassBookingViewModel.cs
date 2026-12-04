using CLBVo.Models;

namespace CLBVo.ViewModels;

public sealed class MemberClassBookingViewModel
{
    public DateTime SelectedDate { get; set; }
    public bool HasActiveSubscription { get; set; }
    public List<ClassScheduleBookingOption> Schedules { get; set; } = new();
    public List<ClassBooking> ActiveBookings { get; set; } = new();
}

public sealed class ClassScheduleBookingOption
{
    public ClassSchedule Schedule { get; set; } = null!;
    public int BookedCount { get; set; }
    public bool IsBookedByMember { get; set; }
    public bool CanBook { get; set; }
}
