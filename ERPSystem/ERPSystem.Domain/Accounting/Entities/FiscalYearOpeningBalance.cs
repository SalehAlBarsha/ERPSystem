using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

/// <summary>
/// Stores opening balances per fiscal year when OpeningBalanceMode.FiscalYearTable is used.
/// </summary>
public class FiscalYearOpeningBalance : AuditableEntity
{
    public int FiscalYearId { get; set; }
    public FiscalYear FiscalYear { get; set; } = null!;

    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public decimal DebitBalance { get; set; }
    public decimal CreditBalance { get; set; }

    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }

    public string? Notes { get; set; }
}
