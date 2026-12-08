using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class Voucher : AuditableEntity
{
    public string VoucherNumber { get; set; } = string.Empty;
    public VoucherType VoucherType { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty; 
    
    // How the money is received/paid
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Safe;
    
    // The main account (Safe/Bank/Check/Account) affected
    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public int? SafeId { get; set; }
    public Safe? Safe { get; set; }

    public int? BankId { get; set; }
    public Bank? Bank { get; set; }

    public int? CurrencyId { get; set; }
    public Currency? Currency { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;

    // Check specific fields
    public string? CheckNumber { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBankName { get; set; }
    public CheckStatus CheckStatus { get; set; } = CheckStatus.None;
    public DateTime? CheckClearedDate { get; set; }
    public int? CheckClearingJournalEntryId { get; set; }
    public JournalEntry? CheckClearingJournalEntry { get; set; }
    public string? CheckBounceReason { get; set; }

    // Multiple lines for multiple customers/vendors
    public ICollection<VoucherLine> Lines { get; set; } = new List<VoucherLine>();
    public ICollection<VoucherAllocation> Allocations { get; set; } = new List<VoucherAllocation>();

    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }
    public byte[]? RowVersion { get; set; }
}
