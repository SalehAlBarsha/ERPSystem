using ERPSystem.Domain.Common;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Sales.Entities;

namespace ERPSystem.Domain.Accounting.Entities;

public class VoucherAllocation : AuditableEntity
{
    public int VoucherId { get; set; }
    public Voucher Voucher { get; set; } = null!;

    public int? SalesInvoiceId { get; set; }
    public SalesInvoice? SalesInvoice { get; set; }

    public int? PurchaseInvoiceId { get; set; }
    public PurchaseInvoice? PurchaseInvoice { get; set; }

    public decimal AllocatedAmount { get; set; }
    public DateTime AllocationDate { get; set; } = DateTime.Today;
    public string? Notes { get; set; }
}
