
using CLBVo.Filters;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Text.Json;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin,Staff")]
[RequireRolePermission("ai-assistant")]
[Route("admin/assistant")]
public sealed class AdminAiAssistantController : Controller
{
    private readonly AdminAiService _assistant;

    public AdminAiAssistantController(AdminAiService assistant)
    {
        _assistant = assistant;
    }

    [HttpGet("")]
    public IActionResult Index()
    {
        return View();
    }

    [HttpPost("ask")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(16384)]
    [EnableRateLimiting("RegistrationPolicy")]
    public async Task<IActionResult> Ask(
        [FromForm] string? question,
        [FromForm] string? historyJson)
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
            string reply;

            if (User.IsInRole("Admin"))
            {
                // Admin được sử dụng báo cáo quản trị.
                reply = await _assistant.AskAsync(
                    question,
                    history,
                    HttpContext.RequestAborted);
            }
            else if (User.IsInRole("Staff"))
            {
                // Staff chỉ được sử dụng dữ liệu thuộc phạm vi cá nhân.
                reply = await _assistant.AskStaffAsync(
                    userId,
                    question,
                    history,
                    HttpContext.RequestAborted);
            }
            else
            {
                return Forbid();
            }

            return Json(new
            {
                reply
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
}
