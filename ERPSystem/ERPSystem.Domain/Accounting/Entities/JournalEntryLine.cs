using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class JournalEntryLine : BaseEntity
{
    public int JournalEntryId { get; set; }
    public JournalEntry JournalEntry { get; set; } = null!;
    
    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;
    
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    
    // Amounts converted to base currency for balancing and reporting
    public decimal BaseDebitAmount { get; set; }
    public decimal BaseCreditAmount { get; set; }
    
    public string? Description { get; set; }
    public int LineOrder { get; set; }
    
    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }
    
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }
}
