using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Cryptography;

namespace CLBVo.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("RegistrationPolicy")]
[ValidateAntiForgeryToken]
public class AIChatController : ControllerBase
{
    private const int MaxMessageLength = 500;
    private const int MaxHistoryMessages = 8;
    private const int MaxHistoryTextLength = 4000;
    private readonly AiChatService _aiService;
    private readonly AiAssistantService _assistant;

    public AIChatController(AiChatService aiService, AiAssistantService assistant)
    {
        _aiService = aiService;
        _assistant = assistant;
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
        var guestKey = EnsureGuestSessionKey();
        var result = await _assistant.AskAsync(
            User,
            msg,
            history,
            request.PageContext,
            request.ConversationId,
            guestKey,
            HttpContext.RequestAborted);
        return Ok(new { reply = result.Reply, conversationId = result.ConversationId.ToString(), scope = result.Scope, mode = result.Mode });
    }

    /// <summary>Khách/Member bấm "Gặp nhân viên": chuyển hội thoại hiện tại sang hỗ trợ trực tiếp.</summary>
    [HttpPost("human")]
    public async Task<IActionResult> RequestHuman([FromBody] ChatClearRequest? request)
    {
        var guestKey = EnsureGuestSessionKey();
        var result = await _assistant.RequestHumanAsync(
            User, request?.ConversationId, guestKey, request?.PageContext, HttpContext.RequestAborted);
        if (result == null)
            return BadRequest(new { reply = "Hội thoại này không hỗ trợ chuyển nhân viên. Tài khoản Staff/Admin vui lòng dùng trang trợ lý quản trị." });
        return Ok(new { reply = result.Reply, conversationId = result.ConversationId.ToString(), scope = result.Scope, mode = result.Mode });
    }

    /// <summary>Chủ hội thoại đóng phiên người thật để quay lại trợ lý AI.</summary>
    [HttpPost("back-to-ai")]
    public async Task<IActionResult> BackToAi([FromBody] ChatClearRequest? request)
    {
        if (request?.ConversationId == null || request.ConversationId == Guid.Empty)
            return BadRequest(new { reply = "Chưa có hội thoại để quay lại AI." });
        var guestKey = EnsureGuestSessionKey();
        var result = await _assistant.ReturnToAiForOwnerAsync(
            User, request.ConversationId.Value, guestKey, HttpContext.RequestAborted);
        if (result == null)
            return BadRequest(new { reply = "Không tìm thấy hội thoại của bạn." });
        return Ok(new { reply = result.Reply, conversationId = result.ConversationId.ToString(), scope = result.Scope, mode = result.Mode });
    }

    public class ChatRequest
    {
        public string Message { get; set; } = "";

        public List<ChatHistoryMessage?>? History { get; set; } = new();

        public string? PageContext { get; set; }
        public Guid? ConversationId { get; set; }
    }

    [HttpGet("history")]
    public async Task<IActionResult> History([FromQuery] Guid? conversationId)
    {
        var guestKey = EnsureGuestSessionKey();
        var history = await _assistant.GetHistoryAsync(User, conversationId, guestKey, HttpContext.RequestAborted);
        return Ok(new {
            messages = history.Select(m => new { role = m.Role, text = m.Text, senderName = m.SenderName, createdAt = m.CreatedAt })
        });
    }

    [HttpGet("sync")]
    public async Task<IActionResult> Sync([FromQuery] Guid? conversationId, [FromQuery] string? after)
    {
        var guestKey = EnsureGuestSessionKey();
        var (messages, staffUnread, mode, dbId) = await _assistant.GetSyncAsync(User, conversationId, after, guestKey, HttpContext.RequestAborted);
        return Ok(new
        {
            conversationId = dbId.ToString(),
            mode,
            staffUnread,
            messages = messages.Select(m => new { role = m.Role, text = m.Text, senderName = m.SenderName, createdAt = m.CreatedAt })
        });
    }

    [HttpPost("clear")]
    public async Task<IActionResult> Clear([FromBody] ChatClearRequest? request)
    {
        var guestKey = EnsureGuestSessionKey();
        var newId = await _assistant.ClearAsync(User, request?.ConversationId, guestKey, request?.PageContext, HttpContext.RequestAborted);
        return Ok(new { conversationId = newId.ToString() });
    }

    /// <summary>Cookie httpOnly ngẫu nhiên cho khách chưa đăng nhập (chỉ khi chưa xác thực).</summary>
    private string? EnsureGuestSessionKey()
    {
        if (User.Identity?.IsAuthenticated == true) return null;
        if (Request.Cookies.TryGetValue(AiConversationStore.SessionCookieName, out var existing)
            && !string.IsNullOrWhiteSpace(existing)
            && existing.Length >= 16 && existing.Length <= 120)
            return existing;
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        Response.Cookies.Append(AiConversationStore.SessionCookieName, key, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            Path = "/",
            MaxAge = TimeSpan.FromDays(30)
        });
        return key;
    }

    public sealed class ChatClearRequest
    {
        public Guid? ConversationId { get; set; }
        public string? PageContext { get; set; }
    }
}