namespace ERPSystem.Domain.Accounting.Enums;

public enum BankReconciliationStatus
{
    Draft = 1,
    Reconciled = 2
}

public enum AssetStatus
{
    Active = 1,
    FullyDepreciated = 2,
    Disposed = 3
}

public enum BudgetStatus
{
    Draft = 1,
    Approved = 2,
    Closed = 3
}

public enum RecurringFrequency
{
    Monthly = 1,
    Quarterly = 2,
    SemiAnnual = 3,
    Annual = 4
}
