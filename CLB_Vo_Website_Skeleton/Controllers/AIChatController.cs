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
        var localReply = await _aiService.GetLocalReplyAsync(msg, HttpContext.RequestAborted);
        return Ok(new { reply = localReply });
    }

    public class ChatRequest
    {
        public string Message { get; set; } = "";

        public List<ChatHistoryMessage?>? History { get; set; } = new();
    }
}