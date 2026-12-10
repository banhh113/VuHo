namespace CLBVo.Models;

/// <summary>
/// Một hội thoại AI. Người dùng đã đăng nhập được liên kết bằng UserId (Identity).
/// Khách chưa đăng nhập dùng mã phiên ngẫu nhiên (SessionKey) lưu ở cookie httpOnly,
/// không chứa bất kỳ danh tính nào do trình duyệt tự khai báo.
/// </summary>
public class AiConversation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string? UserId { get; set; }

    public string? SessionKey { get; set; }

    /// <summary>public | member | staff | admin</summary>
    public string Scope { get; set; } = "public";

    /// <summary>Trang người dùng đang mở khi bắt đầu hội thoại (chỉ để tham khảo, tối đa 200 ký tự).</summary>
    public string? PageContext { get; set; }

    /// <summary>
    /// Chế độ hội thoại: "ai" = AI tự trả lời (mặc định);
    /// "human" = đã chuyển sang người thật (Admin/Staff), AI tạm dừng trả lời tự động.
    /// </summary>
    public string Mode { get; set; } = "ai";

    /// <summary>UserId (Identity) của Admin/Staff đang tiếp nhận; null khi chưa có người tiếp nhận hoặc đang ở chế độ AI.</summary>
    public string? AssignedToUserId { get; set; }

    /// <summary>Tên hiển thị của người tiếp nhận (hiển thị cho khách biết ai đang hỗ trợ).</summary>
    public string? AssignedToName { get; set; }

    public DateTime? HumanRequestedAt { get; set; }
    public DateTime? HumanAssignedAt { get; set; }

    /// <summary>Khách/Member đã đọc tới tin người thật cuối cùng lúc nào (để hộp thư biết hội thoại nào có tin chờ).</summary>
    public DateTime? OwnerLastReadAt { get; set; }

    public DateTime? StaffLastReadAt { get; set; }

    public DateTime CreatedAt { get; set; } = CLBVo.Helpers.TimeHelper.NowVN();
    public DateTime UpdatedAt { get; set; } = CLBVo.Helpers.TimeHelper.NowVN();

    public List<AiChatMessage> Messages { get; set; } = new();
}

public class AiChatMessage
{
    public long Id { get; set; }
    public Guid ConversationId { get; set; }
    public AiConversation? Conversation { get; set; }

    /// <summary>user (khách/Member) | assistant (AI) | staff (Admin/Staff trả lời trực tiếp) | system (thông báo hệ thống)</summary>
    public string Role { get; set; } = "";

    /// <summary>Tên người gửi hiển thị kèm tin (chỉ dùng cho tin staff/system; tin user để null).</summary>
    public string? SenderName { get; set; }

    public string Text { get; set; } = "";

    public DateTime CreatedAt { get; set; } = CLBVo.Helpers.TimeHelper.NowVN();
}
