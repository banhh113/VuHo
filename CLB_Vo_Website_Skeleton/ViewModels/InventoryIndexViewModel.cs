using CLBVo.Models;

namespace CLBVo.ViewModels;

public sealed class InventoryIndexViewModel
{
    public List<Product> Products { get; set; } = new();
    public PagedList<InventoryMovement> Movements { get; set; } = null!;
    public string? Keyword { get; set; }
    public int? ProductId { get; set; }
}
