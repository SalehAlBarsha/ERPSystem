using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class ItemWarehouseBalance : BaseEntity
{
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public decimal Quantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    // Available = Quantity - ReservedQuantity (computed)
    public decimal AverageCost { get; set; }
    public decimal TotalValue { get; set; }  // = Quantity * AverageCost
}
