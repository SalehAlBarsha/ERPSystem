using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Application.Accounting.Settings.DTOs;

public class AccountingSettingsDto
{
    public int Id { get; set; }
    public string IncomeStatementRevenueAccounts { get; set; } = string.Empty;
    public string IncomeStatementCOGSAccounts { get; set; } = string.Empty;
    public string IncomeStatementAdminExpensesAccounts { get; set; } = string.Empty;
    public string IncomeStatementSellingExpensesAccounts { get; set; } = string.Empty;
    public string IncomeStatementOtherRevenuesAccounts { get; set; } = string.Empty;
    public string IncomeStatementOtherExpensesAccounts { get; set; } = string.Empty;

    public string RevenueExpenseRevenueAccounts { get; set; } = string.Empty;
    public string RevenueExpenseExpenseAccounts { get; set; } = string.Empty;

    public bool AllowEditPostedEntries { get; set; }

    public int? RetainedEarningsAccountId { get; set; }
    public bool UseCheckLifecycle { get; set; } = true;
    public int? ChecksUnderCollectionAccountId { get; set; }
    public int? NotesPayableAccountId { get; set; }
    public int? FxGainAccountId { get; set; }
    public int? FxLossAccountId { get; set; }
    public OpeningBalanceMode OpeningBalanceMode { get; set; } = OpeningBalanceMode.AccountField;
    public PartyBalanceSource PartyBalanceSource { get; set; } = PartyBalanceSource.StoredLedger;
}
