using ERPSystem.Domain.Common;
using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Domain.Procurement.Entities;

public class ProcurementSettings : BaseEntity
{
    // Auto-numbering prefixes
    public string PurchaseRequestPrefix { get; set; } = "PR-";
    public string PurchaseOrderPrefix { get; set; } = "PO-";
    public string GoodsReceiptPrefix { get; set; } = "GR-";
    public string ReceiptInspectionPrefix { get; set; } = "RI-";

    // Policies
    public bool RequireApprovalForPurchaseRequest { get; set; } = true;
    public bool RequireApprovalForPurchaseOrder { get; set; } = true;
    
    // Timing
    public InspectionTiming DefaultInspectionTiming { get; set; } = InspectionTiming.BeforeReceipt;

    // General terms
    public string? DefaultPurchaseOrderTerms { get; set; }
}
