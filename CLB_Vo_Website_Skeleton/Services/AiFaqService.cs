using System.Globalization;
using System.Text;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

/// <summary>
/// Câu trả lời mẫu do Admin/Staff cài đặt (trang quản lý FAQ).
/// Khớp câu hỏi theo cụm từ khóa sau khi bỏ dấu tiếng Việt và chuyển chữ thường,
/// nên "Boxing là gì?", "boxing la gi" hay "BOXING LÀ GÌ" đều khớp cùng một mục.
/// Không dùng SQL mờ: tải các mục đang bật rồi so khớp trong bộ nhớ (danh sách FAQ nhỏ).
/// </summary>
public sealed class AiFaqService
{
    private readonly AppDbContext _db;

    public AiFaqService(AppDbContext db) => _db = db;

    /// <summary>
    /// Chuẩn hóa để so khớp: bỏ dấu (kể cả đ/Đ), về chữ thường, thu gọn khoảng trắng và dấu câu.
    /// "Boxing tập sao?" -&gt; "boxing tap sao"
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var decomposed = text.ToLowerInvariant()
            .Replace('đ', 'd')
            .Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            if (char.IsLetterOrDigit(ch))
                sb.Append(ch);
            else
                sb.Append(' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// Tìm câu trả lời mẫu khớp nhất với câu hỏi của (khách | Member).
    /// Ưu tiên: độ dài cụm từ khóa khớp dài nhất, rồi Priority cao nhất.
    /// Trả về null nếu không có mục nào khớp để luồng AI thông thường tiếp tục xử lý.
    /// </summary>
    public async Task<string?> FindAnswerAsync(string question, bool isMember, CancellationToken cancellationToken = default)
    {
        var normalizedQuestion = Normalize(question);
        if (normalizedQuestion.Length == 0) return null;

        var faqs = await _db.AiFaqs.AsNoTracking()
            .Where(f => f.IsActive && (!isMember ? f.AppliesToPublic : f.AppliesToMember))
            .OrderByDescending(f => f.Priority)
            .ToListAsync(cancellationToken);
        if (faqs.Count == 0) return null;

        AiFaq? best = null;
        var bestScore = 0;
        foreach (var faq in faqs)
        {
            var score = MatchScore(faq, normalizedQuestion);
            if (score > bestScore)
            {
                bestScore = score;
                best = faq;
            }
        }
        if (best == null) return null;

        var answer = best.Answer?.Trim();
        return string.IsNullOrWhiteSpace(answer) ? null : answer;
    }

    /// <summary>Điểm khớp: 0 = không khớp; lớn hơn = cụm từ khóa khớp dài hơn (ưu tiên câu hỏi cụ thể hơn).</summary>
    public static int MatchScore(AiFaq faq, string normalizedQuestion)
    {
        if (faq == null || string.IsNullOrWhiteSpace(normalizedQuestion)) return 0;
        var best = 0;
        foreach (var rawKeyword in SplitKeywords(faq.Keywords))
        {
            var keyword = Normalize(rawKeyword);
            if (keyword.Length == 0) continue;
            if (normalizedQuestion.Contains(keyword, StringComparison.Ordinal))
                best = Math.Max(best, keyword.Length);
        }

        if (best == 0)
        {
            // Cho phép hỏi theo chủ đề: "boxing là gì" cũng nên khớp mục chủ đề "Boxing là gì?" kể cả khi chưa khai báo từ khóa.
            var topic = Normalize(faq.Topic);
            if (topic.Length >= 4 && normalizedQuestion.Contains(topic, StringComparison.Ordinal))
                best = topic.Length;
        }
        return best;
    }

    /// <summary>Tách danh sách từ khóa theo dấu chấm phẩy hoặc dấu phẩy.</summary>
    public static IReadOnlyList<string> SplitKeywords(string? keywords)
    {
        if (string.IsNullOrWhiteSpace(keywords)) return Array.Empty<string>();
        return keywords
            .Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .ToList();
    }

    /// <summary>Danh sách FAQ cho trang quản lý (kể cả mục đang tắt).</summary>
    public async Task<IReadOnlyList<AiFaq>> ListAsync(CancellationToken cancellationToken = default) =>
        await _db.AiFaqs.AsNoTracking()
            .OrderByDescending(f => f.Priority)
            .ThenBy(f => f.Topic)
            .ToListAsync(cancellationToken);

    public async Task<AiFaq?> GetAsync(long id, CancellationToken cancellationToken = default) =>
        await _db.AiFaqs.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

    /// <summary>Chuẩn hóa dữ liệu nhập từ form trước khi lưu.</summary>
    public static (string Topic, string Keywords, string Answer) CleanInput(string? topic, string? keywords, string? answer) =>
        ((topic ?? "").Trim(), (keywords ?? "").Trim(), (answer ?? "").Trim());

    public async Task<AiFaq> CreateAsync(AiFaq faq, string userId, CancellationToken cancellationToken = default)
    {
        var now = TimeHelper.NowVN();
        faq.CreatedAt = now;
        faq.UpdatedAt = now;
        faq.CreatedByUserId = userId;
        faq.UpdatedByUserId = userId;
        _db.AiFaqs.Add(faq);
        await _db.SaveChangesAsync(cancellationToken);
        return faq;
    }

    public async Task<bool> UpdateAsync(AiFaq faq, string userId, CancellationToken cancellationToken = default)
    {
        var existing = await _db.AiFaqs.FirstOrDefaultAsync(f => f.Id == faq.Id, cancellationToken);
        if (existing == null) return false;
        existing.Topic = faq.Topic.Trim();
        existing.Keywords = faq.Keywords.Trim();
        existing.Answer = faq.Answer.Trim();
        existing.Priority = faq.Priority;
        existing.IsActive = faq.IsActive;
        existing.AppliesToPublic = faq.AppliesToPublic;
        existing.AppliesToMember = faq.AppliesToMember;
        existing.UpdatedByUserId = userId;
        existing.UpdatedAt = TimeHelper.NowVN();
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        var existing = await _db.AiFaqs.FirstOrDefaultAsync(f => f.Id == id, cancellationToken);
        if (existing == null) return false;
        _db.AiFaqs.Remove(existing);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Câu mẫu mặc định, chỉ được tạo khi bảng còn trống (không ghi đè dữ liệu Admin đã cài).
    /// </summary>
    public async Task EnsureSeedAsync(CancellationToken cancellationToken = default)
    {
        if (await _db.AiFaqs.AnyAsync(cancellationToken)) return;
        var now = TimeHelper.NowVN();
        _db.AiFaqs.AddRange(
            new AiFaq
            {
                Topic = "Boxing là gì?",
                Keywords = "boxing là gì; boxing la gi; boxing là môn gì; môn boxing",
                Answer = "Boxing là môn võ đấm bốc hiện đại: người tập dùng găng tay thi đấu theo luật bảo vệ an toàn, tập phản xạ, di chuyển, sức bền và độ chính xác của cú đấm. Tại CLB, người mới thường bắt đầu bằng khởi động, học tư thế cơ bản, cách ra đấm và phòng thủ, sau đó mới tập luyện nâng cao dần theo hướng dẫn của huấn luyện viên.",
                Priority = 10,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new AiFaq
            {
                Topic = "Boxing tập sao?",
                Keywords = "boxing tập sao; tap boxing sao; boxing tập như thế nào; học boxing sao; tập boxing như thế nào",
                Answer = "Người mới tập boxing thường đi theo lộ trình: khởi động kỹ, học tư thế đứng và di chuyển, tập các cú đấm cơ bản (đấm thẳng, đấm móc, đấm trên) trên bao cát hoặc đích tập với HLV hướng dẫn, kết hợp tập thể lực và nhịp thở. Buổi đầu không nên tập quá nặng; bạn nên mang đồ thể thao thoải mái, uống đủ nước và tập dưới sự giám sát của huấn luyện viên. Nếu bạn muốn thử, hãy đăng ký tập thử để CLB tư vấn lịch phù hợp.",
                Priority = 10,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            });
        await _db.SaveChangesAsync(cancellationToken);
    }
}
