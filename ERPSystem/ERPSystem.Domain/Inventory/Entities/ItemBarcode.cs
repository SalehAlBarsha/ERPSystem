using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class ItemBarcode : BaseEntity
{
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;
    
    public string Barcode { get; set; } = string.Empty;
    
    public int? UnitOfMeasureId { get; set; }
    public UnitOfMeasure? UnitOfMeasure { get; set; }
    
    public string? Description { get; set; }
}
