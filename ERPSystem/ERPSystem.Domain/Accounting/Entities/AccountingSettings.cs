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
}
