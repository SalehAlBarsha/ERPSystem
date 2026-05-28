using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Domain.Procurement.Entities;

public class SupplierFollowUp : AuditableEntity
{
    public DateTime FollowUpDate { get; set; }
    public FollowUpMethod Method { get; set; }
    public FollowUpResult Result { get; set; }
    
    public string? Notes { get; set; }
    public DateTime? NextFollowUpDate { get; set; }

    public int VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;

    public int? PurchaseOrderId { get; set; }
    public PurchaseOrder? PurchaseOrder { get; set; }
}
