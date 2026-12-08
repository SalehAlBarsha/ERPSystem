using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class Budget : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public int FiscalYearId { get; set; }
    public FiscalYear FiscalYear { get; set; } = null!;

    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    public BudgetStatus Status { get; set; } = BudgetStatus.Draft;
    public string? Notes { get; set; }

    public ICollection<BudgetLine> Lines { get; set; } = new List<BudgetLine>();
}

public class BudgetLine : BaseEntity
{
    public int BudgetId { get; set; }
    public Budget Budget { get; set; } = null!;

    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    public int PeriodMonth { get; set; } // 1..12 or 0 for full-year line
    public decimal AllocatedAmount { get; set; }
    public string? Notes { get; set; }
}
