using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class Voucher : AuditableEntity
{
    public string VoucherNumber { get; set; } = string.Empty;
    public VoucherType VoucherType { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal Amount { get; set; }
    
    // For Receipt: Cash/Bank Account (Debit), Related Account (Credit)
    // For Payment: Cash/Bank Account (Credit), Related Account (Debit)
    public int AccountId { get; set; } 
    public Account Account { get; set; } = null!;
    
    public int RelatedAccountId { get; set; } 
    public Account RelatedAccount { get; set; } = null!;
    
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty; 
    
    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }
}
