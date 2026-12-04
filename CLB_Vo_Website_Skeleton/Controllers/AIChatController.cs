using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CLBVo.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("RegistrationPolicy")]
public class AIChatController : ControllerBase
{
    private const int MaxMessageLength = 500;
    private const int MaxHistoryMessages = 8;
    private const int MaxHistoryTextLength = 4000;
    private readonly AiChatService _aiService;

    public AIChatController(AiChatService aiService)
    {
        _aiService = aiService;
    }

    [HttpPost("ask")]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { reply = "Vui lòng nhập câu hỏi." });

        var msg = request.Message.Trim();

        if (msg.Length > MaxMessageLength)
            return BadRequest(new { reply = $"Câu hỏi quá dài (tối đa {MaxMessageLength} ký tự)." });

        var requestedHistory = request.History ?? new List<ChatHistoryMessage?>();
        if (requestedHistory.Count > MaxHistoryMessages)
            return BadRequest(new { reply = "Lịch sử hội thoại quá dài. Vui lòng tải lại trang và thử lại." });
        if (requestedHistory.Count % 2 != 0)
            return BadRequest(new { reply = "Lịch sử hội thoại không hợp lệ." });

        for (var index = 0; index < requestedHistory.Count; index++)
        {
            var turn = requestedHistory[index];
            var expectedRole = index % 2 == 0 ? "user" : "assistant";
            if (turn == null
                || !string.Equals(turn.Role, expectedRole, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(turn.Text)
                || turn.Text.Length > (expectedRole == "user" ? MaxMessageLength : MaxHistoryTextLength))
            {
                return BadRequest(new { reply = "Lịch sử hội thoại không hợp lệ." });
            }
        }

        var history = requestedHistory.Select(turn => turn!).ToList();
        var aiReply = await _aiService.GetAiReplyAsync(msg, history, HttpContext.RequestAborted);
        if (!string.IsNullOrEmpty(aiReply))
        {
            return Ok(new { reply = aiReply });
        }

        var lowerMsg = msg.ToLowerInvariant();

        if (lowerMsg.Contains("boxing") || lowerMsg.Contains("đấm"))
        {
            return Ok(new { reply = "Boxing (Quyền Anh) tại CLB Vũ Hổ tập trung vào kỹ thuật ra đòn tay, né tránh và di chuyển linh hoạt. Rất tốt cho việc rèn luyện thể lực và phản xạ." });
        }
        if (lowerMsg.Contains("kickboxing") || lowerMsg.Contains("đá"))
        {
            return Ok(new { reply = "Kickboxing là sự kết hợp giữa đấm bốc và đá. Bộ môn này giúp phát triển toàn diện cơ thể, đặc biệt là sức mạnh của chân và sự dẻo dai." });
        }
        if (lowerMsg.Contains("đăng ký") || lowerMsg.Contains("tập thử"))
        {
            return Ok(new { reply = "Bạn có thể đăng ký tư vấn hoặc tập thử tại /dang-ky. CLB sẽ liên hệ theo thông tin bạn cung cấp." });
        }
        if (lowerMsg.Contains("địa chỉ") || lowerMsg.Contains("ở đâu"))
        {
            return Ok(new { reply = "Bạn xem địa chỉ và bản đồ các cơ sở mới nhất tại mục Liên hệ trên trang chủ nhé." });
        }
        if (lowerMsg.Contains("giờ") || lowerMsg.Contains("lịch"))
        {
            return Ok(new { reply = "Bạn xem lịch tập và giờ hoạt động mới nhất trên trang chủ nhé." });
        }
        if (lowerMsg.Contains("học phí") || lowerMsg.Contains("giá"))
        {
            return Ok(new { reply = "Bạn xem các gói tập và học phí hiện tại tại /goi-tap nhé." });
        }

        return Ok(new { reply = "Xin chào! Tôi là trợ lý ảo của CLB Vũ Hổ. Tôi có thể giúp bạn tìm hiểu về các bộ môn Boxing/Kickboxing, địa chỉ, lịch tập hoặc hướng dẫn đăng ký tập thử. Bạn cần hỏi gì ạ?" });
    }

    public class ChatRequest
    {
        public string Message { get; set; } = "";

        public List<ChatHistoryMessage?>? History { get; set; } = new();
    }
}