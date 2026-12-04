using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CLBVo.Models;

public class TrainingPackage
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên gói")]
    [MaxLength(200)]
    public string Name { get; set; } = ""; // VD: Gói Cơ Bản, Gói Nâng Cao

    [MaxLength(100)]
    public string? SessionsPerWeek { get; set; } // VD: "3 buổi/tuần", "4 buổi/tuần"

    [Column(TypeName = "decimal(18,0)")]
    [Range(0, double.MaxValue, ErrorMessage = "Học phí phải lớn hơn hoặc bằng 0")]
    public decimal PricePerMonth { get; set; } // VD: 399000

    public string? Benefits { get; set; } // Lưu dạng HTML hoặc text (VD: "Tập luyện bài bản; Hướng dẫn kỹ thuật...")
    
    public string? Bonus3Months { get; set; }
    public string? Bonus6Months { get; set; }
    public string? Bonus12Months { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; } = 0;
}