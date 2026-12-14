namespace CLBVo.Helpers;

/// <summary>
/// Công tắc cấu hình cho các tính năng bảo mật dùng chung.
/// Chỉ cần đổi <c>Security:TwoFactorEnabled</c> trong appsettings.json
/// (hoặc biến môi trường <c>Security__TwoFactorEnabled</c>) là bật/tắt
/// toàn bộ xác thực hai bước của hệ thống, không cần sửa code:
/// <list type="bullet">
/// <item>true: đăng nhập bắt nhập mã authenticator nếu tài khoản đã bật 2FA,
/// Admin bị ép bật sau thời hạn, Staff được gợi ý bật, trang QR hoạt động.</item>
/// <item>false (mặc định): bỏ qua bước 2 khi đăng nhập, không ép/gợi ý bật,
/// ẩn trang thiết lập QR và nút tắt 2FA trong AdminUsers.</item>
/// </list>
/// Giá trị trong DB (<c>TwoFactorEnabled</c> của từng user) được giữ nguyên
/// khi tắt công tắc, nên bật lại là tính năng hoạt động như cũ.
/// </summary>
public static class SecuritySettings
{
    public const string TwoFactorEnabledKey = "Security:TwoFactorEnabled";
    public const string AdminDeadlineDaysKey = "Security:AdminTwoFactorDeadlineDays";

    public static bool IsTwoFactorEnabled(IConfiguration configuration) =>
        configuration.GetValue<bool>(TwoFactorEnabledKey);
}
