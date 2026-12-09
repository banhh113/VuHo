using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CLBVo.Models;

public enum InventoryMovementType
{
    Opening = 0,
    Inbound = 1,
    Outbound = 2,
    Adjustment = 3
}

public class InventoryMovement
{
    public long Id { get; set; }

    public int? ProductId { get; set; }
    public Product? Product { get; set; }

    [Required, MaxLength(200)]
    public string ProductName { get; set; } = "";

    public InventoryMovementType Type { get; set; }

    public int QuantityDelta { get; set; }
    public int QuantityBefore { get; set; }
    public int QuantityAfter { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    public decimal? UnitCost { get; set; }

    [MaxLength(150)]
    public string? SupplierName { get; set; }

    [Required, MaxLength(300)]
    public string Reason { get; set; } = "";

    [MaxLength(120)]
    public string? ReferenceKey { get; set; }

    [MaxLength(450)]
    public string? CreatedByUserId { get; set; }

    [MaxLength(150)]
    public string? CreatedByName { get; set; }

    public DateTime CreatedAt { get; set; }
}
