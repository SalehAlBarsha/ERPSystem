using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class ItemBatch : AuditableEntity
{
    public string BatchNumber { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsFrozen { get; set; } = false;

    public ICollection<ItemBatchBalance> Balances { get; set; } = new List<ItemBatchBalance>();
}
