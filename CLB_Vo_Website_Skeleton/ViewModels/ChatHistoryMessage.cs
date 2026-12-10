namespace CLBVo.ViewModels;

public sealed class ChatHistoryMessage
{
    /// <summary>user | assistant | staff | system</summary>
    public string Role { get; set; } = "";

    public string Text { get; set; } = "";

    /// <summary>Tên người gửi hiển thị kèm tin (chỉ có với tin staff/system).</summary>
    public string? SenderName { get; set; }

    public DateTime CreatedAt { get; set; }
}
