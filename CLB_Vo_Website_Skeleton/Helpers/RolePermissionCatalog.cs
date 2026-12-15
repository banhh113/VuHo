namespace CLBVo.Helpers;

public sealed record RolePermissionDefinition(string Key, string Name, string Description);

public static class RolePermissionCatalog
{
    public static readonly IReadOnlyList<RolePermissionDefinition> All = new[]
    {
        new RolePermissionDefinition("dashboard", "Trang quản trị", "Xem bảng điều khiển quản trị."),
        new RolePermissionDefinition("registrations", "Đăng ký tập thử", "Xem và xử lý yêu cầu đăng ký tập thử."),
        new RolePermissionDefinition("check-in", "Điểm danh QR", "Tạo mã QR để võ sinh quét và ghi nhận điểm danh."),
        new RolePermissionDefinition("club-content", "Quản lý nội dung", "Quản lý bài viết, sự kiện, thư viện ảnh, thành tích và liên kết mạng xã hội."),
        new RolePermissionDefinition("training-management", "Đào tạo & CLB", "Quản lý thành viên, giải đấu, lịch tập, cơ sở và gói tập."),
        new RolePermissionDefinition("feedback-management", "Quản lý đánh giá", "Quản lý đánh giá và ghi chú tiến bộ của võ sinh."),
        new RolePermissionDefinition("shop-management", "Cửa hàng & bán hàng", "Quản lý sản phẩm, tồn kho, đơn hàng và bán hàng tại quầy."),
        new RolePermissionDefinition("payment-management", "Thanh toán & ngân hàng", "Quản lý yêu cầu thanh toán gói tập và tài khoản ngân hàng."),
        new RolePermissionDefinition("ai-assistant", "Trợ lý AI quản trị", "Trợ lý báo cáo chỉ dành cho Admin; Staff và Member không thể truy cập."),
        new RolePermissionDefinition("financial-management", "Thu chi CLB", "Xem số liệu thu chi và gửi đề xuất chi phí."),
        new RolePermissionDefinition("inventory-management", "Nhật ký kho", "Xem và ghi nhận các giao dịch nhập, xuất, điều chỉnh kho."),
        new RolePermissionDefinition("club-settings", "Cài đặt CLB", "Chỉnh sửa thông tin công khai của câu lạc bộ."),
        new RolePermissionDefinition("member-portal", "Trang cá nhân võ sinh", "Xem hồ sơ, gói tập và chức năng trang cá nhân."),
        new RolePermissionDefinition("member-feedback", "Gửi đánh giá", "Gửi và xem đánh giá, tiến bộ cá nhân."),
        new RolePermissionDefinition("member-payments", "Thanh toán gói tập", "Tạo yêu cầu thanh toán và xác nhận đã chuyển khoản."),
        new RolePermissionDefinition("shop-use", "Mua hàng", "Sử dụng giỏ hàng và xem đơn mua của bản thân."),
        new RolePermissionDefinition("support-inbox", "Hộp thư hỗ trợ", "Xem và trả lời trực tiếp khách trong khung chat khi khách chuyển sang người thật. Cấp riêng cho Staff/HLV cần trực hộp thư."),
        new RolePermissionDefinition("coach-schedule", "Lịch dạy huấn luyện viên", "Xem lịch dạy và danh sách lớp được phân công."),
        new RolePermissionDefinition("class-management", "Quản lý lớp học", "Quản lý lớp học, xếp võ sinh vào lớp, chuyển lớp và gỡ khỏi lớp.")
    };

    public static bool Contains(string key) => All.Any(item => item.Key == key);

    // Chức năng được phép cấu hình cho từng role trên màn Phân quyền.
    // Nhóm quản trị (/admin/*) chỉ dành cho Staff (Admin toàn quyền ngầm);
    // Coach/Member chỉ thấy quyền của khu vực mình dùng — chặn bật nhầm các
    // quyền quản trị khiến role nhận thông báo/truy cập vào trang bị cấm.
    public static IReadOnlyList<RolePermissionDefinition> PermissionsForRole(string roleName) => roleName switch
    {
        "Staff" => All.Where(permission =>
            permission.Key is not ("member-portal" or "member-feedback" or "member-payments"
                or "shop-use" or "coach-schedule")).ToList(),
        "Coach" => All.Where(permission => permission.Key is
            "check-in" or "feedback-management" or "coach-schedule" or "support-inbox"
            or "shop-use" or "member-payments" or "member-feedback").ToList(),
        "Member" => All.Where(permission => permission.Key is
            "member-portal" or "member-feedback" or "member-payments" or "shop-use").ToList(),
        _ => All
    };

    /// <summary>
    /// Role có mở được URL của thông báo nghiệp vụ quản trị này không.
    /// URL /admin/* cần Staff/Admin kèm permission tương ứng; URL /coach/*
    /// cần Coach. Role không vào được đích thì không gửi thông báo tránh lỗi
    /// "Mở liên quan -> Truy cập bị từ chối" ở khu HLV.
    /// </summary>
    public static bool CanAccessUrl(string roleName, string permissionKey, string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return true;
        if (url.StartsWith("/admin/", StringComparison.OrdinalIgnoreCase))
            return roleName is "Admin" or "Staff"
                && PermissionsForRole(roleName).Any(p => p.Key == permissionKey);
        if (url.StartsWith("/coach/", StringComparison.OrdinalIgnoreCase)
            || url.Equals("/coach", StringComparison.OrdinalIgnoreCase))
            return roleName is "Admin" or "Coach";
        return true;
    }

    public static IReadOnlyList<string> DefaultPermissionsFor(string roleName) => roleName switch
    {
        "Staff" => new[]
        {
            "dashboard", "registrations", "check-in", "feedback-management",
            "shop-management", "payment-management", "member-payments", "shop-use",
            "financial-management", "inventory-management",
            "coach-schedule", "class-management", "ai-assistant", "support-inbox"
        },
        "Coach" => new[]
        {
            // HLV có trang HLV riêng (/coach), KHÔNG cấp dashboard quản trị:
            // các trang /admin/* cần quyền tương ứng nên Coach không lọt vào.
            // "shop-use"/"member-payments"/"member-feedback" để HLV vẫn
            // mua hàng, thanh toán gói tập và góp ý như người dùng thường.
            "check-in", "feedback-management",
            "coach-schedule", "support-inbox", "shop-use",
            "member-payments", "member-feedback"
        },
        "Member" => new[]
        {
            "member-portal", "member-feedback", "member-payments", "shop-use"
        },
        _ => Array.Empty<string>()
    };
}
