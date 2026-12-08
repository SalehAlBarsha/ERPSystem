using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class Account : AuditableEntity
{
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    
    public AccountType AccountType { get; set; }
    public AccountNature AccountNature { get; set; }
    
    public int? ParentAccountId { get; set; }
    public Account? ParentAccount { get; set; }
    public ICollection<Account> SubAccounts { get; set; } = new List<Account>();
    
    public int Level { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsSummary { get; set; } = false;
    
    public decimal OpeningBalance { get; set; } = 0m;
    public CashFlowCategory CashFlowCategory { get; set; } = CashFlowCategory.Auto;
    
    public ICollection<JournalEntryLine> JournalEntryLines { get; set; } = new List<JournalEntryLine>();
    public byte[]? RowVersion { get; set; }
}
