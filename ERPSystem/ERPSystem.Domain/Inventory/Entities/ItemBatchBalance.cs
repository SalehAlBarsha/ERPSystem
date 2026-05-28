using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class ItemBatchBalance : BaseEntity
{
    public int ItemBatchId { get; set; }
    public ItemBatch ItemBatch { get; set; } = null!;
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
    
    public decimal Quantity { get; set; }
    public decimal ReservedQuantity { get; set; }
}
