using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class AccountingSettings : AuditableEntity
{
    // Income Statement mapping (comma-separated account codes or IDs)
    public string IncomeStatementRevenueAccounts { get; set; } = string.Empty;
    public string IncomeStatementCOGSAccounts { get; set; } = string.Empty;
    public string IncomeStatementAdminExpensesAccounts { get; set; } = string.Empty;
    public string IncomeStatementSellingExpensesAccounts { get; set; } = string.Empty;
    public string IncomeStatementOtherRevenuesAccounts { get; set; } = string.Empty;
    public string IncomeStatementOtherExpensesAccounts { get; set; } = string.Empty;

    // Revenues & Expenses mapping (comma-separated account codes or IDs)
    public string RevenueExpenseRevenueAccounts { get; set; } = string.Empty;
    public string RevenueExpenseExpenseAccounts { get; set; } = string.Empty;

    // Audit and Control Settings
    public bool AllowEditPostedEntries { get; set; } = false;

    // Year-End Closing Settings
    public int? RetainedEarningsAccountId { get; set; }

    // Check Lifecycle Settings (true = intermediary Checks Under Collection / Notes Payable, false = direct Bank posting)
    public bool UseCheckLifecycle { get; set; } = true;
    public int? ChecksUnderCollectionAccountId { get; set; }
    public int? NotesPayableAccountId { get; set; }

    // Opening Balance & Party Balance Modes (both optional/configurable)
    public OpeningBalanceMode OpeningBalanceMode { get; set; } = OpeningBalanceMode.AccountField;
    public PartyBalanceSource PartyBalanceSource { get; set; } = PartyBalanceSource.StoredLedger;

    // Foreign Exchange Gain / Loss Settings
    public int? FxGainAccountId { get; set; }
    public int? FxLossAccountId { get; set; }
}
