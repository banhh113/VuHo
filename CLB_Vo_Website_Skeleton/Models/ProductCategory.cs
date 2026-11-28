using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public class ProductCategory
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên danh mục")]
    [MaxLength(150)]
    public string Name { get; set; } = "";

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; } = 0;

    // Navigation
    public List<Product> Products { get; set; } = new();
}