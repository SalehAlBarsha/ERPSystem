using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;

namespace ERPSystem.Domain.Procurement.Entities;

public class SupplierQuotationLine : BaseEntity
{
    public int SupplierQuotationId { get; set; }
    public SupplierQuotation SupplierQuotation { get; set; } = null!;

    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice => Quantity * UnitPrice;
}
