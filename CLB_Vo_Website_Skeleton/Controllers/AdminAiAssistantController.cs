
using CLBVo.Filters;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Text.Json;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin,Staff,Coach")]
[Route("admin/assistant")]
public sealed class AdminAiAssistantController : Controller
{
    private readonly AdminAiService _assistant;
    private readonly AiAssistantService _unified;
    private readonly AiFaqService _faq;
    private readonly INotificationService _notifications;

    public AdminAiAssistantController(AdminAiService assistant, AiAssistantService unified, AiFaqService faq, INotificationService notifications)
    {
        _assistant = assistant;
        _unified = unified;
        _faq = faq;
        _notifications = notifications;
    }

    [HttpGet("")]
    [RequireRolePermission("ai-assistant")]
    public IActionResult Index()
    {
        return View();
    }

    [HttpPost("ask")]
    [RequireRolePermission("ai-assistant")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(16384)]
    [EnableRateLimiting("RegistrationPolicy")]
    public async Task<IActionResult> Ask(
        [FromForm] string? question,
        [FromForm] string? historyJson,
        [FromForm] string? pageContext = null,
        [FromForm] string? conversationId = null)
    {
        question = question?.Trim();

        if (string.IsNullOrWhiteSpace(question)
            || question.Length > 500)
        {
            return BadRequest(new
            {
                error = "Nhập câu hỏi tối đa 500 ký tự."
            });
        }

        // Kiểm tra lịch sử hội thoại.
        List<ChatHistoryMessage> history;

        try
        {
            history = string.IsNullOrWhiteSpace(historyJson)
                ? new List<ChatHistoryMessage>()
                : JsonSerializer.Deserialize<List<ChatHistoryMessage>>(
                    historyJson,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    }) ?? new List<ChatHistoryMessage>();
        }
        catch (JsonException)
        {
            return BadRequest(new
            {
                error = "Lịch sử hội thoại không hợp lệ."
            });
        }

        // Chỉ cho phép tối đa 4 lượt hỏi và trả lời.
        if (history.Count > 8 || history.Count % 2 != 0)
        {
            return BadRequest(new
            {
                error = "Lịch sử hội thoại không hợp lệ."
            });
        }

        for (var index = 0; index < history.Count; index++)
        {
            var turn = history[index];

            var expectedRole = index % 2 == 0
                ? "user"
                : "assistant";

            if (turn == null
                || !string.Equals(
                    turn.Role,
                    expectedRole,
                    StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(turn.Text)
                || turn.Text.Length >
                    (expectedRole == "user" ? 500 : 1500))
            {
                return BadRequest(new
                {
                    error = "Lịch sử hội thoại không hợp lệ."
                });
            }
        }

        // Lấy ID tài khoản đang đăng nhập.
        var userId = User.FindFirst(
            System.Security.Claims.ClaimTypes.NameIdentifier
        )?.Value;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new
            {
                error = "Không xác định được tài khoản."
            });
        }

        try
        {
            if (!User.IsInRole("Admin") && !User.IsInRole("Staff"))
            {
                return Forbid();
            }

            Guid? parsedConversationId = null;
            if (!string.IsNullOrWhiteSpace(conversationId)
                && Guid.TryParse(conversationId, out var cid))
            {
                parsedConversationId = cid;
            }

            // Backend dùng chung (widget + trang Admin cùng một orchestrator).
            // Phân quyền Staff/Admin vẫn do AiAssistantService -> AdminAiService xử lý theo phiên đăng nhập.
            var result = await _unified.AskAsync(
                User,
                question,
                history,
                pageContext,
                parsedConversationId,
                null,
                HttpContext.RequestAborted);

            return Json(new
            {
                reply = result.Reply,
                conversationId = result.ConversationId.ToString(),
                scope = result.Scope,
                mode = result.Mode
            });
        }
        catch (OperationCanceledException)
            when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            return StatusCode(499, new
            {
                error = "Yêu cầu đã bị hủy."
            });
        }
        catch (Exception)
        {
            return StatusCode(503, new
            {
                error = "Trợ lý đang gặp sự cố. Hãy thử lại sau."
            });
        }
    }

    [HttpGet("history")]
    [RequireRolePermission("ai-assistant")]
    public async Task<IActionResult> History([FromQuery] Guid? conversationId)
    {
        var history = await _unified.GetHistoryAsync(User, conversationId, null, HttpContext.RequestAborted);
        return Json(new { messages = history.Select(m => new { role = m.Role, text = m.Text, senderName = m.SenderName, createdAt = m.CreatedAt }) });
    }

    // ===== Hộp thư hỗ trợ trực tiếp (khách/Member <-> Admin/Staff) =====

    [HttpGet("inbox")]
    [RequireRolePermission("support-inbox")]
    public async Task<IActionResult> Inbox()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrWhiteSpace(userId))
            await _notifications.MarkUrlAsReadAsync(userId, AdminNotificationUrls.SupportInbox, HttpContext.RequestAborted);
        return View();
    }

    [HttpGet("inbox-data")]
    [RequireRolePermission("support-inbox")]
    public async Task<IActionResult> InboxData([FromQuery] bool humanOnly = true)
    {
        var items = await _unified.GetInboxAsync(User, humanOnly, HttpContext.RequestAborted);
        return Json(new
        {
            items = items.Select(i => new
            {
                conversationId = i.ConversationId.ToString(),
                scope = i.Scope,
                pageContext = i.PageContext,
                mode = i.Mode,
                assignedToName = i.AssignedToName,
                updatedAt = i.UpdatedAt,
                lastMessageText = i.LastMessageText,
                lastMessageRole = i.LastMessageRole,
                lastMessageAt = i.LastMessageAt,
                hasCustomerUnread = i.HasCustomerUnread,
                isMine = i.IsMine
            })
        });
    }

    [HttpGet("conversation/{id:guid}")]
    [RequireRolePermission("support-inbox")]
    public async Task<IActionResult> Conversation(Guid id)
    {
        var history = await _unified.GetConversationForStaffAsync(User, id, HttpContext.RequestAborted);
        return Json(new { messages = history.Select(m => new { role = m.Role, text = m.Text, senderName = m.SenderName, createdAt = m.CreatedAt }) });
    }

    [HttpPost("conversation/{id:guid}/assign")]
    [RequireRolePermission("support-inbox")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(Guid id)
    {
        var result = await _unified.AssignToStaffAsync(User, id, HttpContext.RequestAborted);
        if (result == null) return BadRequest(new { error = "Không tiếp nhận được hội thoại này." });
        return Json(new { reply = result.Reply, conversationId = result.ConversationId.ToString(), mode = result.Mode });
    }

    [HttpPost("conversation/{id:guid}/reply")]
    [RequireRolePermission("support-inbox")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> StaffReply(Guid id, [FromForm] string? message)
    {
        var text = message?.Trim();
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2000)
            return BadRequest(new { error = "Tin nhắn không hợp lệ (tối đa 2000 ký tự)." });
        var result = await _unified.StaffReplyAsync(User, id, text, HttpContext.RequestAborted);
        if (result == null) return BadRequest(new { error = "Không gửi được tin nhắn." });
        return Json(new { reply = result.Reply, conversationId = result.ConversationId.ToString(), mode = result.Mode });
    }

    [HttpPost("conversation/{id:guid}/close")]
    [RequireRolePermission("support-inbox")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseHuman(Guid id)
    {
        var result = await _unified.CloseHumanSessionAsync(User, id, HttpContext.RequestAborted);
        if (result == null) return BadRequest(new { error = "Không đóng được phiên hỗ trợ này." });
        return Json(new { reply = result.Reply, conversationId = result.ConversationId.ToString(), mode = result.Mode });
    }

    // ===== Cài đặt câu trả lời mẫu (FAQ) cho trợ lý AI =====

    [HttpGet("faq")]
    [RequireRolePermission("ai-assistant")]
    public async Task<IActionResult> Faq()
    {
        await _faq.EnsureSeedAsync(HttpContext.RequestAborted);
        ViewBag.Faqs = await _faq.ListAsync(HttpContext.RequestAborted);
        return View();
    }

    [HttpGet("faq/{id:long}/edit")]
    [RequireRolePermission("ai-assistant")]
    public async Task<IActionResult> FaqEdit(long id)
    {
        var faq = await _faq.GetAsync(id, HttpContext.RequestAborted);
        if (faq == null) return NotFound();
        ViewBag.Faq = faq;
        return View("FaqForm");
    }

    [HttpGet("faq/new")]
    [RequireRolePermission("ai-assistant")]
    public IActionResult FaqNew()
    {
        ViewBag.Faq = null;
        return View("FaqForm");
    }

    [HttpPost("faq/save")]
    [RequireRolePermission("ai-assistant")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(16384)]
    public async Task<IActionResult> FaqSave(
        [FromForm] long id,
        [FromForm] string? topic,
        [FromForm] string? keywords,
        [FromForm] string? answer,
        [FromForm] int priority,
        [FromForm] string? isActive,
        [FromForm] string? appliesToPublic,
        [FromForm] string? appliesToMember)
    {
        var (cleanTopic, cleanKeywords, cleanAnswer) = AiFaqService.CleanInput(topic, keywords, answer);
        if (string.IsNullOrWhiteSpace(cleanTopic) || cleanTopic.Length > 200
            || string.IsNullOrWhiteSpace(cleanAnswer) || cleanAnswer.Length > 4000)
        {
            TempData["AiError"] = "Chủ đề tối đa 200 ký tự, câu trả lời tối đa 4000 ký tự và không được để trống.";
            return RedirectToAction(nameof(Faq));
        }

        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "";
        var faq = new CLBVo.Models.AiFaq
        {
            Id = id,
            Topic = cleanTopic,
            Keywords = cleanKeywords,
            Answer = cleanAnswer,
            Priority = Math.Clamp(priority, 0, 100),
            IsActive = isActive == "on",
            AppliesToPublic = appliesToPublic == "on",
            AppliesToMember = appliesToMember == "on"
        };

        if (id <= 0)
            await _faq.CreateAsync(faq, userId, HttpContext.RequestAborted);
        else if (!await _faq.UpdateAsync(faq, userId, HttpContext.RequestAborted))
            return NotFound();

        TempData["AiOk"] = "Đã lưu câu trả lời mẫu.";
        return RedirectToAction(nameof(Faq));
    }

    [HttpPost("faq/{id:long}/delete")]
    [RequireRolePermission("ai-assistant")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FaqDelete(long id)
    {
        await _faq.DeleteAsync(id, HttpContext.RequestAborted);
        TempData["AiOk"] = "Đã xóa câu trả lời mẫu.";
        return RedirectToAction(nameof(Faq));
    }

    [HttpPost("clear")]
    [RequireRolePermission("ai-assistant")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear([FromForm] string? conversationId, [FromForm] string? pageContext)
    {
        Guid? parsed = null;
        if (!string.IsNullOrWhiteSpace(conversationId) && Guid.TryParse(conversationId, out var cid))
            parsed = cid;
        var newId = await _unified.ClearAsync(User, parsed, null, pageContext, HttpContext.RequestAborted);
        return Json(new { conversationId = newId.ToString() });
    }
}
