using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class PhysicalCountLine : BaseEntity
{
    public int PhysicalCountId { get; set; }
    public PhysicalCount PhysicalCount { get; set; } = null!;

    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public decimal SystemQuantity { get; set; }
    public decimal CountedQuantity { get; set; }
    public decimal DifferenceQuantity => CountedQuantity - SystemQuantity;

    public decimal UnitCost { get; set; }
    public decimal DifferenceValue => DifferenceQuantity * UnitCost;

    public string? Notes { get; set; }
    public int? ItemBatchId { get; set; }
    public ItemBatch? ItemBatch { get; set; }
}
