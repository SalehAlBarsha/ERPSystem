using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

/// <summary>
/// Tracks subsidiary ledger movements and running balance for each vendor.
/// </summary>
public class VendorLedger : AuditableEntity
{
    public int VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;

    public DateTime TransactionDate { get; set; }
    public string TransactionType { get; set; } = string.Empty; // Purchase, Payment, Return, Clearing
    public string ReferenceNumber { get; set; } = string.Empty;
    public int? ReferenceId { get; set; }

    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningBalance { get; set; }

    public string? Notes { get; set; }
}
