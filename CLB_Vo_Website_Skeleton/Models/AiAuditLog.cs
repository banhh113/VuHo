using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;

namespace CLBVo.Models;

/// <summary>
/// Nhật ký kiểm toán truy xuất dữ liệu của AI chatbot (chỉ metadata nghiệp vụ).
/// Tuyệt đối không lưu nội dung câu hỏi/câu trả lời, số điện thoại, email,
/// API key hay bất kỳ thông tin cá nhân nào — chỉ lưu vai trò, ý định,
/// tên công cụ, số bản ghi truy xuất, có gọi Gemini hay không, thành công/
/// lỗi, thời gian xử lý. Dùng để giám sát quyền và chất lượng routing.
/// </summary>
public class AiAuditLog
{
    public long Id { get; set; }

    /// <summary>public | member | staff | coach | admin (AiScope phía server).</summary>
    [MaxLength(20)]
    public string Scope { get; set; } = "";

    /// <summary>Ý định đã nhận diện (VD: club-coach-count, coach-schedule, member-package...).</summary>
    [MaxLength(80)]
    public string Intent { get; set; } = "";

    /// <summary>Tên công cụ backend đã thực thi (VD: GetClubCoachCount) hoặc intent-router.</summary>
    [MaxLength(120)]
    public string ToolName { get; set; } = "";

    /// <summary>Số bản ghi/số liệu công cụ đã truy xuất (0 nếu bị từ chối hoặc không có dữ liệu).</summary>
    public int RecordCount { get; set; }

    public bool GeminiCalled { get; set; }

    public bool Success { get; set; }

    /// <summary>Loại lỗi nếu thất bại (VD: Forbidden, NoData, GeminiUnavailable) — không lưu stack trace.</summary>
    [MaxLength(120)]
    public string? ErrorType { get; set; }

    /// <summary>Thời gian xử lý lượt hỏi (ms).</summary>
    public int LatencyMs { get; set; }

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();
}
