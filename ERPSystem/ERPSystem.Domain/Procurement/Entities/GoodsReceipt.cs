using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Domain.Procurement.Entities;

public class GoodsReceipt : AuditableEntity
{
    public string ReceiptNumber { get; set; } = string.Empty;
    public DateTime ReceiptDate { get; set; }
    public GoodsReceiptStatus Status { get; set; } = GoodsReceiptStatus.Draft;
    
    public string? ReceivedBy { get; set; }
    public string? Notes { get; set; }

    public int VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;

    public int PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public ICollection<GoodsReceiptLine> Lines { get; set; } = new List<GoodsReceiptLine>();
    public ICollection<ReceiptInspection> Inspections { get; set; } = new List<ReceiptInspection>();
}
