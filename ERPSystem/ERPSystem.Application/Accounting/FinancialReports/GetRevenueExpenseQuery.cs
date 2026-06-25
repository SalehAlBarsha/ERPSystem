using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetRevenueExpenseQuery : IRequest<RevenueExpenseResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
}

public class RevenueExpenseResult
{
    public List<RevenueExpenseItem> Revenues { get; set; } = new();
    public decimal TotalRevenues { get; set; }

    public List<RevenueExpenseItem> Expenses { get; set; } = new();
    public decimal TotalExpenses { get; set; }

    public decimal Surplus { get; set; } // TotalRevenues - TotalExpenses (positive = Surplus, negative = Deficit)
    public bool IsConfigured { get; set; }
}

public class RevenueExpenseItem
{
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public decimal SharePercentage { get; set; } // Percentage of this item relative to total category
}

public class GetRevenueExpenseQueryHandler : IRequestHandler<GetRevenueExpenseQuery, RevenueExpenseResult>
{
    private readonly IERPDbContext _context;

    public GetRevenueExpenseQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<RevenueExpenseResult> Handle(GetRevenueExpenseQuery request, CancellationToken cancellationToken)
    {
        // 1. Fetch settings
        var settings = await _context.AccountingSettings.FirstOrDefaultAsync(cancellationToken);
        
        bool isConfigured = settings != null && (
            !string.IsNullOrEmpty(settings.RevenueExpenseRevenueAccounts) ||
            !string.IsNullOrEmpty(settings.RevenueExpenseExpenseAccounts)
        );

        // 2. Fetch all accounts
        var accounts = await _context.Accounts.AsNoTracking().ToListAsync(cancellationToken);
        var accountsMap = accounts.ToDictionary(a => a.Id);

        // 3. Query period transactions
        var entryQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= request.FromDate
                     && l.JournalEntry.EntryDate <= request.ToDate);

        if (request.CostCenterId.HasValue)
        {
            var costCenterIds = await GetCostCenterAndDescendants(request.CostCenterId.Value, cancellationToken);
            entryQuery = entryQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));
        }

        var periodBalances = await entryQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                TotalDebit = g.Sum(l => l.DebitAmount),
                TotalCredit = g.Sum(l => l.CreditAmount)
            })
            .ToListAsync(cancellationToken);

        var balanceLookup = periodBalances.ToDictionary(
            b => b.AccountId,
            b => (TotalDebit: b.TotalDebit, TotalCredit: b.TotalCredit)
        );

        // Parse mapped accounts or fallback
        List<int> revenueAccountIds;
        List<int> expenseAccountIds;

        if (isConfigured && settings != null)
        {
            revenueAccountIds = ParseIds(settings.RevenueExpenseRevenueAccounts);
            expenseAccountIds = ParseIds(settings.RevenueExpenseExpenseAccounts);
        }
        else
        {
            revenueAccountIds = accounts.Where(a => a.AccountType == AccountType.Revenue && !a.IsSummary).Select(a => a.Id).ToList();
            expenseAccountIds = accounts.Where(a => a.AccountType == AccountType.Expense && !a.IsSummary).Select(a => a.Id).ToList();
        }

        // Build list for Revenues
        var revenuesList = BuildItemsList(revenueAccountIds, balanceLookup, accountsMap, isRevenue: true);
        var totalRevenues = revenuesList.Sum(r => r.Balance);

        // Build list for Expenses
        var expensesList = BuildItemsList(expenseAccountIds, balanceLookup, accountsMap, isRevenue: false);
        var totalExpenses = expensesList.Sum(e => e.Balance);

        // Calculate Share Percentages
        foreach (var r in revenuesList)
        {
            r.SharePercentage = totalRevenues > 0 ? (r.Balance / totalRevenues) * 100 : 0;
        }

        foreach (var e in expensesList)
        {
            e.SharePercentage = totalExpenses > 0 ? (e.Balance / totalExpenses) * 100 : 0;
        }

        return new RevenueExpenseResult
        {
            Revenues = revenuesList.OrderByDescending(r => r.Balance).ToList(),
            TotalRevenues = totalRevenues,
            Expenses = expensesList.OrderByDescending(e => e.Balance).ToList(),
            TotalExpenses = totalExpenses,
            Surplus = totalRevenues - totalExpenses,
            IsConfigured = isConfigured
        };
    }

    private List<int> ParseIds(string commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated)) return new();
        return commaSeparated.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s, out var id) ? id : 0)
            .Where(id => id > 0)
            .ToList();
    }

    private List<RevenueExpenseItem> BuildItemsList(List<int> accountIds, Dictionary<int, (decimal TotalDebit, decimal TotalCredit)> balanceLookup, 
        Dictionary<int, Account> accountsMap, bool isRevenue)
    {
        var resultList = new List<RevenueExpenseItem>();

        foreach (var accId in accountIds)
        {
            if (accountsMap.TryGetValue(accId, out var acc))
            {
                var idsToAggregate = new List<int>();
                if (acc.IsSummary)
                {
                    idsToAggregate.AddRange(accountsMap.Values
                        .Where(a => !a.IsSummary && a.AccountCode.StartsWith(acc.AccountCode))
                        .Select(a => a.Id));
                }
                else
                {
                    idsToAggregate.Add(accId);
                }

                decimal balanceSum = 0;
                foreach (var id in idsToAggregate)
                {
                    if (balanceLookup.TryGetValue(id, out var bal))
                    {
                        decimal net = isRevenue ? (bal.TotalCredit - bal.TotalDebit) : (bal.TotalDebit - bal.TotalCredit);
                        balanceSum += net;
                    }
                }

                if (balanceSum != 0 || !acc.IsSummary)
                {
                    resultList.Add(new RevenueExpenseItem
                    {
                        AccountCode = acc.AccountCode,
                        AccountNameAr = acc.AccountNameAr,
                        AccountNameEn = acc.AccountNameEn,
                        Balance = balanceSum
                    });
                }
            }
        }

        return resultList;
    }

    private async Task<List<int>> GetCostCenterAndDescendants(int parentId, CancellationToken cancellationToken)
    {
        var allCostCenters = await _context.CostCenters.AsNoTracking().ToListAsync(cancellationToken);
        var result = new List<int> { parentId };
        
        void AddChildren(int pId)
        {
            var children = allCostCenters.Where(c => c.ParentId == pId).Select(c => c.Id).ToList();
            foreach (var childId in children)
            {
                if (!result.Contains(childId))
                {
                    result.Add(childId);
                    AddChildren(childId);
                }
            }
        }
        
        AddChildren(parentId);
        return result;
    }
}
