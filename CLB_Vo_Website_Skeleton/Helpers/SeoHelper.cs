using System.Net;
using System.Text.RegularExpressions;

namespace CLBVo.Helpers;

/// <summary>Tiện ích SEO: tạo đoạn mô tả ngắn (meta description) từ nội dung bài viết.</summary>
public static class SeoHelper
{
    private static readonly Regex Tags = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    /// <summary>Bỏ thẻ HTML, gộp khoảng trắng, cắt gọn theo từ và thêm "…" nếu bị cắt.</summary>
    public static string Excerpt(string? html, int maxLength = 160)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var text = WebUtility.HtmlDecode(Tags.Replace(html, " "));
        text = Spaces.Replace(text, " ").Trim();
        if (text.Length <= maxLength) return text;

        var cut = text.Substring(0, maxLength);
        var lastSpace = cut.LastIndexOf(' ');
        if (lastSpace > maxLength / 2) cut = cut.Substring(0, lastSpace);
        return cut.TrimEnd(' ', ',', '.', ';', ':') + "…";
    }
}
