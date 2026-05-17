using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class FiscalYear : AuditableEntity
{
    public string YearName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; } = false;
    
    public ICollection<FiscalPeriod> Periods { get; set; } = new List<FiscalPeriod>();
}
