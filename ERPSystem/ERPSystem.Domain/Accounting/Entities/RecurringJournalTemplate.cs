using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class RecurringJournalTemplate : AuditableEntity
{
    public string TemplateName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ReferencePrefix { get; set; }

    public RecurringFrequency Frequency { get; set; } = RecurringFrequency.Monthly;
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime NextRunDate { get; set; } = DateTime.Today;
    public DateTime? EndDate { get; set; }
    public DateTime? LastRunDate { get; set; }

    public int? CurrencyId { get; set; }
    public Currency? Currency { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;

    public bool AutoPost { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<RecurringJournalTemplateLine> Lines { get; set; } = new List<RecurringJournalTemplateLine>();
}

public class RecurringJournalTemplateLine : BaseEntity
{
    public int RecurringJournalTemplateId { get; set; }
    public RecurringJournalTemplate RecurringJournalTemplate { get; set; } = null!;

    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Description { get; set; }

    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }

    public int LineOrder { get; set; }
}
