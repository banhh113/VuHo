using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CLBVo.Models;

public class Product
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn danh mục")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn danh mục")]
    public int CategoryId { get; set; }
    [ForeignKey("CategoryId")]
    public ProductCategory? Category { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên sản phẩm")]
    [MaxLength(200)]
    public string Name { get; set; } = "";

    [Required, MaxLength(30)]
    public string UnitName { get; set; } = "cái";

    [Range(0, int.MaxValue)]
    public int MinimumStock { get; set; } = 5;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    [Range(0, double.MaxValue, ErrorMessage = "Giá phải lớn hơn hoặc bằng 0")]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Tồn kho phải lớn hơn hoặc bằng 0")]
    public int Stock { get; set; } = 0;

    [MaxLength(500)]
    public string? ImageUrl { get; set; }

    public bool IsActive { get; set; } = true;

    // Chống bán quá tồn kho (Optimistic Concurrency)
    [Timestamp]
    public byte[]? RowVersion { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

}
