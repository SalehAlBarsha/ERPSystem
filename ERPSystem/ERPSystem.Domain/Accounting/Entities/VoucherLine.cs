using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class VoucherLine : AuditableEntity
{
    public int VoucherId { get; set; }
    public Voucher Voucher { get; set; } = null!;

    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }
}
