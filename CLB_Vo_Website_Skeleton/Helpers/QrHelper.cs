using System.Security.Cryptography;
using System.Text;
using QRCoder;

namespace CLBVo.Helpers;

public static class QrHelper
{
    public static string GenerateAttendanceNonce()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    }

    public static string GenerateAttendanceToken(string nonce, string secretKey)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
        var signature = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(nonce)))
            .ToLowerInvariant();

        return $"{nonce}_{signature}";
    }

    public static bool ValidateAttendanceToken(string? token, string activeNonce, string secretKey)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;

        var parts = token.Split('_');
        if (parts.Length != 2
            || parts[0].Length != 32
            || parts[1].Length != 64
            || activeNonce.Length != 32
            || !parts[0].All(Uri.IsHexDigit)
            || !parts[1].All(Uri.IsHexDigit)
            || !activeNonce.All(Uri.IsHexDigit))
        {
            return false;
        }

        var tokenNonce = Encoding.ASCII.GetBytes(parts[0]);
        var currentNonce = Encoding.ASCII.GetBytes(activeNonce);
        if (!CryptographicOperations.FixedTimeEquals(tokenNonce, currentNonce)) return false;

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
        var expectedSignature = hmac.ComputeHash(Encoding.UTF8.GetBytes(activeNonce));
        var actualSignature = Convert.FromHexString(parts[1]);

        return CryptographicOperations.FixedTimeEquals(expectedSignature, actualSignature);
    }

    public static string GenerateQrBase64(string text)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);
        byte[] qrCodeBytes = qrCode.GetGraphic(20);
        return $"data:image/png;base64,{Convert.ToBase64String(qrCodeBytes)}";
    }
}
