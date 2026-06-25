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
}
