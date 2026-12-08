using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CLBVo.Models;

public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int? ProductId { get; set; }
    public Product? Product { get; set; }

    // Lưu lại tên và giá tại thời điểm bán (phòng trường hợp sau này đổi giá)
    [MaxLength(200)]
    public string ProductName { get; set; } = "";

    [Column(TypeName = "decimal(18,0)")]
    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }
}
