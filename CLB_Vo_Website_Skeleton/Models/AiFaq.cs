namespace CLBVo.Models;

/// <summary>
/// Câu trả lời mẫu do Admin/Staff tự cài đặt cho trợ lý AI.
/// Khi khách/Member hỏi khớp từ khóa (không phân biệt dấu, hoa thường),
/// AI ưu tiên trả lời đúng nội dung đã cài trước khi gọi Gemini.
/// </summary>
public class AiFaq
{
    public long Id { get; set; }

    /// <summary>Chủ đề hiển thị, ví dụ "Boxing là gì?".</summary>
    public string Topic { get; set; } = "";

    /// <summary>
    /// Danh sách từ khóa/cụm từ khóa khớp câu hỏi, phân cách bằng dấu chấm phẩy (;).
    /// Ví dụ: boxing là gì; boxing la gi; tập boxing sao
    /// </summary>
    public string Keywords { get; set; } = "";

    /// <summary>Nội dung câu trả lời mẫu sẽ gửi cho người hỏi.</summary>
    public string Answer { get; set; } = "";

    /// <summary>Mức ưu tiên khi nhiều mục cùng khớp (số càng lớn ưu tiên càng cao).</summary>
    public int Priority { get; set; }

    /// <summary>Admin/Staff có thể tắt một mục mà không cần xóa để tạm ngưng dùng.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Áp dụng cho khách chưa đăng nhập và Member (luôn đúng với bản hiện tại; giữ cột để mở rộng sau).</summary>
    public bool AppliesToPublic { get; set; } = true;
    public bool AppliesToMember { get; set; } = true;

    public string? CreatedByUserId { get; set; }
    public string? UpdatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = CLBVo.Helpers.TimeHelper.NowVN();
    public DateTime UpdatedAt { get; set; } = CLBVo.Helpers.TimeHelper.NowVN();
}
