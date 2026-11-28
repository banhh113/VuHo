using System.Text;
using System.Text.Json;

namespace CLBVo.Services;

public class AiChatService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;
    private readonly ILogger<AiChatService> _logger;

    public AiChatService(HttpClient httpClient, IConfiguration config, ILogger<AiChatService> logger)
    {
        _httpClient = httpClient;
        _config = config;
        _logger = logger;
        _httpClient.Timeout = TimeSpan.FromSeconds(10); // Timeout 10s
    }

    // Hàm gửi tin nhắn tới AI
    public async Task<string?> GetAiReplyAsync(string userMessage)
    {
        var apiKey = _config["AISettings:ApiKey"];
        var model = _config["AISettings:Model"] ?? "gemini-1.5-flash";

        // Nếu không có API Key hoặc để mặc định, trả về null để Controller fallback
        if (string.IsNullOrEmpty(apiKey) || apiKey.Contains("YOUR_API_KEY"))
            return null;

        try
        {
            // System Prompt: Ép AI chỉ trả lời trong phạm vi CLB
            var systemPrompt = @"Bạn là trợ lý ảo của CLB Võ thuật Vũ Hổ (Boxing - Kickboxing) tại Biên Hòa, Đồng Nai.
Quy tắc:
1. Chỉ trả lời các câu hỏi liên quan đến CLB (bộ môn, lịch tập, học phí, địa chỉ, đăng ký tập thử).
2. Nếu câu hỏi ngoài phạm vi, hãy lịch sự từ chối và hướng dẫn liên hệ hotline 0948 660 111.
3. Câu trả lời ngắn gọn, thân thiện, tối đa 3 câu.
4. Thông tin CLB: Địa chỉ tại 40 Nguyễn Hoàng, Tam Phước, Biên Hòa. Hotline: 0948 660 111. Học phí từ 399k/tháng.";

            var payload = new
            {
                contents = new[]
                {
                    new
                    {
                        role = "user",
                        parts = new[] { new { text = $"{systemPrompt}\n\nKhách hỏi: {userMessage}" } }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.7,
                    maxOutputTokens = 200
                }
            };

            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}";
            var response = await _httpClient.PostAsync(url, content);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning($"[AI] Lỗi gọi API: {response.StatusCode}");
                return null; // Fallback
            }

            var responseString = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseString);
            var text = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            return text?.Trim();
        }
        catch (Exception ex)
        {
            _logger.LogError($"[AI] Exception: {ex.Message}");
            return null; // Fallback
        }
    }
}