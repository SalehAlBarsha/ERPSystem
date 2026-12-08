namespace ERPSystem.Domain.Accounting.Enums;

/// <summary>
/// Explicit IAS 7 Cash Flow Statement classification for an account.
/// When set to Auto, the system infers classification from AccountType and code/name.
/// </summary>
public enum CashFlowCategory
{
    Auto = 0,
    CashAndEquivalents = 1,
    OperatingWorkingCapital = 2,
    NonCashOperatingAdjustment = 3,
    InvestingActivity = 4,
    FinancingActivity = 5
}
