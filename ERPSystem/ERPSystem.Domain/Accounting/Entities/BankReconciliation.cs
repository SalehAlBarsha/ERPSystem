using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class BankReconciliation : AuditableEntity
{
    public int BankId { get; set; }
    public Bank Bank { get; set; } = null!;

    public DateTime StatementDate { get; set; }
    public decimal StatementEndingBalance { get; set; }
    public decimal BookBalance { get; set; }
    public decimal ClearedBalance { get; set; }
    public decimal BankChargesAmount { get; set; }
    public decimal BankInterestAmount { get; set; }
    public string? Notes { get; set; }

    public BankReconciliationStatus Status { get; set; } = BankReconciliationStatus.Draft;
    public int? AdjustmentJournalEntryId { get; set; }
    public JournalEntry? AdjustmentJournalEntry { get; set; }

    public ICollection<BankReconciliationLine> Lines { get; set; } = new List<BankReconciliationLine>();
}

public class BankReconciliationLine : BaseEntity
{
    public int BankReconciliationId { get; set; }
    public BankReconciliation BankReconciliation { get; set; } = null!;

    public int JournalEntryLineId { get; set; }
    public JournalEntryLine JournalEntryLine { get; set; } = null!;

    public DateTime TransactionDate { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public bool IsCleared { get; set; }
}
