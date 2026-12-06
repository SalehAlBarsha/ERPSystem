using System;
using System.Collections.Generic;

namespace ERPSystem.Application.Accounting.Dashboard.DTOs;

public class DashboardStatsDto
{
    public decimal TotalRevenues { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal NetProfit { get; set; }
    public int TotalJournalEntries { get; set; }
    public int DraftEntriesCount { get; set; }

    public decimal CashAndBankBalance { get; set; }
    public decimal TotalReceivables { get; set; }
    public decimal TotalPayables { get; set; }
    public int PendingChecksCount { get; set; }
    public decimal PendingChecksTotal { get; set; }
    public string? ActiveFiscalYearName { get; set; }
    public bool HasActiveOpenFiscalPeriod { get; set; }

    public List<MonthlyActivityDto> MonthlyActivities { get; set; } = new();
    public List<RecentTransactionDto> RecentTransactions { get; set; } = new();
    public List<string> Alerts { get; set; } = new();
}

public class MonthlyActivityDto
{
    public string Month { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public decimal Expense { get; set; }
}

public class RecentTransactionDto
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Number { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Route { get; set; } = string.Empty;
}
