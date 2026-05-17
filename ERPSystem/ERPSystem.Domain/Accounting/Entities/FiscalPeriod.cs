using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class FiscalPeriod : AuditableEntity
{
    public int FiscalYearId { get; set; }
    public FiscalYear FiscalYear { get; set; } = null!;
    
    public string PeriodName { get; set; } = string.Empty;
    public int PeriodNumber { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; } = false;
    
    public ICollection<JournalEntry> JournalEntries { get; set; } = new List<JournalEntry>();
}
