using ERPSystem.Domain.Common;
using ERPSystem.Domain.Procurement.Enums;

using ERPSystem.Domain.HR.Entities;

namespace ERPSystem.Domain.Procurement.Entities;

public class PurchaseRequest : AuditableEntity
{
    public string RequestNumber { get; set; } = string.Empty;
    public DateTime RequestDate { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public DateTime ExpectedDate { get; set; }
    public PurchaseRequestStatus Status { get; set; } = PurchaseRequestStatus.Draft;
    public string? Notes { get; set; }

    public ICollection<PurchaseRequestLine> Lines { get; set; } = new List<PurchaseRequestLine>();
    public ICollection<SupplierQuotation> Quotations { get; set; } = new List<SupplierQuotation>();
    public ICollection<PurchaseOrder> PurchaseOrders { get; set; } = new List<PurchaseOrder>();
}
