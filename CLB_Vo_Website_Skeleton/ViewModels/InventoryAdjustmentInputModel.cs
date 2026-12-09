using System.ComponentModel.DataAnnotations;
using CLBVo.Models;

namespace CLBVo.ViewModels;

public class InventoryAdjustmentInputModel
{
    public int ProductId { get; set; }

    [EnumDataType(typeof(InventoryMovementType))]
    public InventoryMovementType Type { get; set; } = InventoryMovementType.Adjustment;

    [Range(-1000000, 1000000)]
    public int QuantityDelta { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal? UnitCost { get; set; }

    [StringLength(150)]
    public string? SupplierName { get; set; }

    [Required, StringLength(300, MinimumLength = 3)]
    public string Reason { get; set; } = "";
}
