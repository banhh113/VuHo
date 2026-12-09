using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CLBVo.Helpers;

namespace CLBVo.Models;

public enum OrderStatus
{
    Pending = 0,    // Chờ xử lý
    Paid = 1,       // Đã thanh toán
    Completed = 2,  // Hoàn thành
    Cancelled = 3   // Đã hủy
}

public class Order
{
    public int Id { get; set; }

    // Nếu khách lẻ mua tại quầy (POS), MemberId có thể null
    public int? MemberId { get; set; }
    public Member? Member { get; set; }

    public string CreatedByUserId { get; set; } = ""; // Ai tạo đơn (Admin/Staff hoặc chính Member)

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();

    /// <summary>The first time payment for this order was confirmed.</summary>
    public DateTime? PaidAt { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    [Column(TypeName = "decimal(18,0)")]
    public decimal TotalAmount { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    public decimal SubtotalAmount { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    public decimal DiscountAmount { get; set; }

    public int? DiscountCodeId { get; set; }
    public DiscountCode? DiscountCode { get; set; }

    [MaxLength(40)]
    public string? DiscountCodeSnapshot { get; set; }

    [MaxLength(50)]
    public string PaymentMethod { get; set; } = "Cash"; // Cash, Transfer

    [MaxLength(500)]
    public string? Note { get; set; }

    public List<OrderItem> Items { get; set; } = new();
}
