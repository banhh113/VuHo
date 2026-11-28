using System.Security.Cryptography;
using System.Text;
using QRCoder;

namespace CLBVo.Helpers;

public static class QrHelper
{
    // 1. Tạo token bảo mật: memberId_thờiGian_ChữKý
    public static string GenerateToken(int memberId, string secretKey)
    {
        long timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string payload = $"{memberId}_{timestamp}";
        
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        string signature = Convert.ToHexString(hash).ToLower();

        return $"{payload}_{signature}";
    }

    // 2. Kiểm tra token (có hiệu lực trong 60 giây)
    public static (bool IsValid, int MemberId) ValidateToken(string token, string secretKey, int validSeconds = 60)
    {
        try
        {
            var parts = token.Split('_');
            if (parts.Length != 3) return (false, 0);

            int memberId = int.Parse(parts[0]);
            long timestamp = long.Parse(parts[1]);
            string signature = parts[2];

            // Kiểm tra hết hạn
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (now - timestamp > validSeconds) return (false, 0);

            // Kiểm tra chữ ký
            string payload = $"{memberId}_{timestamp}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            string expectedSignature = Convert.ToHexString(hash).ToLower();

            if (signature != expectedSignature) return (false, 0);

            return (true, memberId);
        }
        catch
        {
            return (false, 0);
        }
    }

    // 3. Tạo ảnh QR dạng Base64 để hiển thị lên thẻ <img>
    public static string GenerateQrBase64(string text)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);
        byte[] qrCodeBytes = qrCode.GetGraphic(20);
        return $"data:image/png;base64,{Convert.ToBase64String(qrCodeBytes)}";
    }
}