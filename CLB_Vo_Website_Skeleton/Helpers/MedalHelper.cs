using System.Text;
using System.Text.RegularExpressions;

namespace CLBVo.Helpers;

/// <summary>
/// Phân loại và hiển thị huy chương. Dữ liệu cũ lưu dạng chuỗi tự do (có thể kèm emoji),
/// dữ liệu mới lưu không emoji — helper này xử lý được cả hai, không cần đổi database.
/// </summary>
public static class MedalHelper
{
    private static readonly Regex NonLetter = new(@"[^\p{L}\p{M}\s]", RegexOptions.Compiled);
    private static readonly Regex Symbols = new(@"[\p{So}\p{Cs}\p{Cn}\uFE0F\u200D]", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    /// <summary>Trả về "gold" | "silver" | "bronze" | "other".</summary>
    public static string GetMedalType(string? medal)
    {
        if (string.IsNullOrWhiteSpace(medal)) return "other";

        // Chuẩn hóa Unicode, chữ thường, đổi ký tự không phải chữ (emoji, dấu câu) thành khoảng trắng
        var normalized = medal.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var clean = NonLetter.Replace(normalized, " ");

        // Khớp theo TỪ nguyên vẹn (tránh "ba" khớp nhầm trong từ khác)
        var words = clean.Split(new[] { " " }, StringSplitOptions.RemoveEmptyEntries);

        if (words.Contains("vàng") || words.Contains("nhất")) return "gold";
        if (words.Contains("bạc") || words.Contains("nhì")) return "silver";
        if (words.Contains("đồng") || words.Contains("ba")) return "bronze";

        // Dữ liệu cũ chỉ có emoji (không kèm chữ)
        if (medal.Contains("🥇")) return "gold";
        if (medal.Contains("🥈")) return "silver";
        if (medal.Contains("🥉")) return "bronze";

        return "other";
    }

    /// <summary>Tên class CSS tương ứng: medal-gold | medal-silver | medal-bronze | medal-other.</summary>
    public static string CssClass(string? medal) => "medal-" + GetMedalType(medal);

    /// <summary>Tên huy chương để hiển thị: bỏ emoji, gộp khoảng trắng.</summary>
    public static string DisplayText(string? medal)
    {
        if (string.IsNullOrWhiteSpace(medal)) return "";
        var text = Symbols.Replace(medal.Normalize(NormalizationForm.FormC), "");
        return Spaces.Replace(text, " ").Trim();
    }
}
