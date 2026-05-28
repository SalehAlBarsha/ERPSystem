using ERPSystem.Domain.Common;
using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Domain.Procurement.Entities;

public class ReceiptInspection : AuditableEntity
{
    public string InspectionNumber { get; set; } = string.Empty;
    public DateTime InspectionDate { get; set; }
    public string? InspectorName { get; set; }
    
    public ReceiptInspectionStatus Status { get; set; } = ReceiptInspectionStatus.Pending;
    public string? Notes { get; set; }

    public int GoodsReceiptId { get; set; }
    public GoodsReceipt GoodsReceipt { get; set; } = null!;

    public ICollection<ReceiptInspectionLine> Lines { get; set; } = new List<ReceiptInspectionLine>();
}
