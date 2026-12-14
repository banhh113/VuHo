using CLBVo.Helpers;
using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public enum RegistrationStatus
{
    New = 0,           // Mới đăng ký, chưa xử lý
    Contacting = 1,    // Đang liên hệ, chưa chốt
    Confirmed = 2,     // Khách đã xác nhận tham gia, có ngày tập thử
    Joined = 3,        // Đã vào tập chính thức (Đã tạo tài khoản)
    Archived = 4,      // Đăng ký ảo / spam / không có nhu cầu
    Cancelled = 5      // Khách hủy
}

public class Registration
{
    public int Id { get; set; }
    public string RegistrationCode { get; set; } = ""; 
    
    public string FullName { get; set; } = "";

    public string Phone { get; set; } = "";

    public string? Email { get; set; }

    public int? Age { get; set; }

    [DataType(DataType.Date)]
    public DateTime? DateOfBirth { get; set; }

    [MaxLength(30)]
    public string? Gender { get; set; }

    [MaxLength(150)]
    public string? GuardianName { get; set; }

    [MaxLength(20)]
    public string? GuardianPhone { get; set; }

    // Bộ môn & cơ sở khách chọn lúc đăng ký tập thử (lưu dạng tên tại thời điểm đăng ký,
    // nên admin đổi tên/xóa mục sau này không làm mất lịch sử đăng ký cũ).
    [MaxLength(100)]
    public string? PreferredMartialArt { get; set; }

    [MaxLength(150)]
    public string? PreferredLocation { get; set; }

    public string? PreferredTime { get; set; }
    public string? Experience { get; set; }       
    public string? Message { get; set; }

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();
    public RegistrationStatus Status { get; set; } = RegistrationStatus.New;

    // Ghi chú & lịch sử liên hệ
    public string? AdminNote { get; set; }
    public string? HandledBy { get; set; } // Nhân viên phụ trách (Admin/Staff)
    
    public DateTime? ContactedAt { get; set; }     // Lần LH gần nhất
    public DateTime? ConfirmedAt { get; set; }     // Ngày xác nhận
    public DateTime? TrialDate { get; set; }       // Ngày tập thử dự kiến
    public DateTime? UpdatedAt { get; set; }       // Lần cập nhật cuối

    // Lịch sử chuyển đổi
    public int? ConvertedMemberId { get; set; }    // ID của Member sau khi chuyển đổi thành công

    // Giữ lại để tương thích ngược (deprecated)
    [Obsolete("Dùng Status thay thế")]
    public bool IsContacted { get; set; } = false;
}