namespace CLBVo.Helpers;

/// <summary>
/// Chèn tham số tối ưu của Cloudinary (định dạng/chất lượng tự động, giới hạn chiều rộng)
/// vào URL ảnh khi HIỂN THỊ. URL gốc trong database không đổi (xóa/thay ảnh vẫn hoạt động).
/// </summary>
public static class CloudinaryUrl
{
    private const string Marker = "/image/upload/";

    public static string Optimize(string? url, int width = 0)
    {
        if (string.IsNullOrEmpty(url)) return url ?? "";
        if (!url.Contains("res.cloudinary.com", StringComparison.OrdinalIgnoreCase)) return url;

        var i = url.IndexOf(Marker, StringComparison.Ordinal);
        if (i < 0) return url;

        var head = url.Substring(0, i + Marker.Length);
        var rest = url.Substring(i + Marker.Length);

        // Đã có transformation (f_..., q_..., w_..., c_...) thì giữ nguyên
        if (rest.StartsWith("f_") || rest.StartsWith("q_") || rest.StartsWith("w_") || rest.StartsWith("c_"))
            return url;

        var transform = width > 0 ? $"f_auto,q_auto,w_{width}/" : "f_auto,q_auto/";
        return head + transform + rest;
    }
}
