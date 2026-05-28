using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Domain.Procurement.Entities;

public class SupplierQuotation : AuditableEntity
{
    public string QuotationNumber { get; set; } = string.Empty;
    public DateTime QuotationDate { get; set; }
    public DateTime ValidUntil { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }
    public SupplierQuotationStatus Status { get; set; } = SupplierQuotationStatus.Draft;

    public int VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;

    public int PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    public ICollection<SupplierQuotationLine> Lines { get; set; } = new List<SupplierQuotationLine>();
}
