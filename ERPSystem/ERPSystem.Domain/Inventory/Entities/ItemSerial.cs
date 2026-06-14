using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.POS.Entities;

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

    // مرجع تتبع آخر مستند بيع تم سحبه عليه
    public int? LastSalesInvoiceId { get; set; }
    public SalesInvoice? LastSalesInvoice { get; set; }
    
    public int? LastPosOrderId { get; set; }
    public PosOrder? LastPosOrder { get; set; }
}

