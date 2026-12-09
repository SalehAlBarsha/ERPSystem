using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class JournalEntry : AuditableEntity
{
    public string EntryNumber { get; set; } = string.Empty;
    public DateTime EntryDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Reference { get; set; }
    
    public JournalEntryStatus Status { get; set; } = JournalEntryStatus.Draft;
    
    public int FiscalPeriodId { get; set; }
    public FiscalPeriod FiscalPeriod { get; set; } = null!;
    
    public int CurrencyId { get; set; }
    public Currency Currency { get; set; } = null!;
    
    public decimal ExchangeRate { get; set; } = 1m;
    
    public DateTime? PostedAt { get; set; }
    public string? PostedBy { get; set; }

    public int? ReversedFromEntryId { get; set; }
    public JournalEntry? ReversedFromEntry { get; set; }
    public bool IsReversal { get; set; }
    
    public ICollection<JournalEntryLine> Lines { get; set; } = new List<JournalEntryLine>();
    public byte[]? RowVersion { get; set; }
}
