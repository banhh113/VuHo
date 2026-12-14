namespace CLBVo.Helpers;

public static class RoleLabels
{
    // Trả về nhãn hiển thị tiếng Việt cho Role.
    // Lưu ý: "Coach" là role Identity thật (seed trong DbSeeder).
    // "HLV" giữ lại làm alias vì dữ liệu cũ (Member.Role/Category) vẫn dùng chuỗi này.
    public static string Get(string? role)
    {
        return role switch
        {
            "Admin" => "Quản trị viên",
            "Staff" => "Quản lý",
            "Coach" or "HLV" => "Huấn luyện viên",
            "Member" => "Võ sinh",
            _ => "Khách"
        };
    }

    // Trả về CSS class (nếu cần tô màu badge)
    public static string GetCssClass(string? role)
    {
        return role switch
        {
            "Admin" => "badge bg-danger",
            "Staff" => "badge bg-warning text-dark",
            "Coach" or "HLV" => "badge bg-info text-dark",
            "Member" => "badge bg-success",
            _ => "badge bg-secondary"
        };
    }
}