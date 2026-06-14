using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;

namespace ERPSystem.Domain.Sales.Entities;

public class ClearingTransaction : AuditableEntity
{
    public string ClearingNumber { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public decimal Amount { get; set; }
    
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    
    public int VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;
    
    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }
    
    public string? Notes { get; set; }
}
