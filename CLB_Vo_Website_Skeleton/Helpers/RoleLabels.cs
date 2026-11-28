namespace CLBVo.Helpers;

public static class RoleLabels
{
    // Trả về nhãn hiển thị tiếng Việt cho Role
    public static string Get(string? role)
    {
        return role switch
        {
            "Admin" => "Quản trị viên",
            "Staff" => "Quản lý",
            "HLV" => "Huấn luyện viên",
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
            "HLV" => "badge bg-info text-dark",
            "Member" => "badge bg-success",
            _ => "badge bg-secondary"
        };
    }
}