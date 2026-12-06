using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class FiscalYear : AuditableEntity
{
    public string YearName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; } = false;
    public DateTime? ClosedAt { get; set; }
    public string? ClosedBy { get; set; }
    public int? ClosingJournalEntryId { get; set; }
    public JournalEntry? ClosingJournalEntry { get; set; }
    public int? OpeningJournalEntryId { get; set; }
    public JournalEntry? OpeningJournalEntry { get; set; }

    public ICollection<FiscalPeriod> Periods { get; set; } = new List<FiscalPeriod>();
    public ICollection<FiscalYearOpeningBalance> OpeningBalances { get; set; } = new List<FiscalYearOpeningBalance>();
}
