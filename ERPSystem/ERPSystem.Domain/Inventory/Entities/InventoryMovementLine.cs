using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class InventoryMovementLine : BaseEntity
{
    public int InventoryMovementId { get; set; }
    public InventoryMovement InventoryMovement { get; set; } = null!;

    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TotalCost { get; set; }  // = Quantity * UnitCost

    // Optional Bin Location
    public string? BinLocation { get; set; }

    public int LineOrder { get; set; }
    public string? Notes { get; set; }

    // Batch link
    public int? ItemBatchId { get; set; }
    public ItemBatch? ItemBatch { get; set; }

    // Serial links
    public ICollection<InventoryMovementLineSerial> SerialLinks { get; set; } = new List<InventoryMovementLineSerial>();

    // Mixed adjustment direction: true = عجز (shortage/outgoing), false = زيادة/فائض (overage/incoming)
    public bool IsShortage { get; set; } = true;
}
