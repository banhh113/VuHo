using CLBVo.Models;

namespace CLBVo.ViewModels;

public class HomeViewModel
{
    public List<Post> Posts { get; set; } = new();
    public List<Member> BoxingMembers { get; set; } = new();
    public List<Member> KickboxingMembers { get; set; } = new();
    public List<Member> Coaches { get; set; } = new();

    // Mới: Trợ giảng
    public List<Member> AssistantCoaches { get; set; } = new();

    public List<ClubEvent> Events { get; set; } = new();
    public List<GalleryImage> Gallery { get; set; } = new();

    public int GoldCount { get; set; }
    public int SilverCount { get; set; }
    public int BronzeCount { get; set; }
    public int TournamentCount { get; set; }

    public List<TournamentResult> TopAchievements { get; set; } = new();

    // Giải đấu mới nhất (để Home có mục bấm vào xem chi tiết bên trong)
    public List<Tournament> LatestTournaments { get; set; } = new();

    public ClubInfo? ClubInfo { get; set; }

    public List<TimeSlot> TimeSlots { get; set; } = new();
    public List<ClubLocation> ClubLocations { get; set; } = new();

    /// <summary>Lớp đang hoạt động hiển thị ở mục "Lớp học" trang chủ.</summary>
    public List<HomeClassCardViewModel> ActiveClasses { get; set; } = new();
}

/// <summary>
/// Thẻ lớp tại trang chủ — chỉ chứa dữ liệu lớp được phép công khai.
/// Không chứa danh sách võ sinh hay thông tin tài khoản cá nhân.
/// </summary>
public class HomeClassCardViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? ClassCode { get; set; }
    public string? Discipline { get; set; }
    public string? CoachName { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? LocationName { get; set; }
    public int EnrolledCount { get; set; }
    public int? Capacity { get; set; }
    public bool IsToday { get; set; }
}