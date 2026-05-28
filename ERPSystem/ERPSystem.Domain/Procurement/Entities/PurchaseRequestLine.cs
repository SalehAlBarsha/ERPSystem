using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;

namespace ERPSystem.Domain.Procurement.Entities;

public class PurchaseRequestLine : BaseEntity
{
    public int PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    
    public int UnitOfMeasureId { get; set; }
    public UnitOfMeasure UnitOfMeasure { get; set; } = null!;
}
