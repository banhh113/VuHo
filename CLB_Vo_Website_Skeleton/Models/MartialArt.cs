namespace CLBVo.Models;

/// <summary>
/// Bộ môn võ thuật do Admin tự quản lý trong phần Đào tạo & CLB.
/// Chỉ những bộ môn được bật <see cref="AllowTrial"/> mới hiện trong
/// dropdown "Bộ môn muốn tập thử" ở form đăng ký tập thử của khách.
/// </summary>
public class MartialArt
{
    public int Id { get; set; }
    public string Name { get; set; } = "";          // VD: "Taekwondo", "Karate"
    public string? Description { get; set; }        // Mô tả ngắn (không bắt buộc)
    public int SortOrder { get; set; } = 0;         // Thứ tự hiển thị
    public bool AllowTrial { get; set; } = true;    // Cho phép khách chọn khi đăng ký tập thử
    public bool IsActive { get; set; } = true;      // Bật/tắt hiển thị
}
