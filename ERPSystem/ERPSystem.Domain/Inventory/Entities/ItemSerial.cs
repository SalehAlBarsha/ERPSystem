using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Enums;

namespace ERPSystem.Domain.Inventory.Entities;

public class ItemSerial : AuditableEntity
{
    public string SerialNumber { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;
    
    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    
    public ItemSerialStatus Status { get; set; } = ItemSerialStatus.Available;
    public decimal Cost { get; set; }
    
    public int? ItemBatchId { get; set; }
    public ItemBatch? ItemBatch { get; set; }
    public DateTime? WarrantyExpirationDate { get; set; }
}
