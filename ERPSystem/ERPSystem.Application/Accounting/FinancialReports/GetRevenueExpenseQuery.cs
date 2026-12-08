using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetRevenueExpenseQuery : IRequest<RevenueExpenseResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public string? UserId { get; set; }
}

public class RevenueExpenseResult
{
    public List<RevenueExpenseItem> Revenues { get; set; } = new();
    public decimal TotalRevenues { get; set; }

    public List<RevenueExpenseItem> Expenses { get; set; } = new();
    public decimal TotalExpenses { get; set; }

    public decimal Surplus { get; set; }
    public bool IsConfigured { get; set; }
}

public class RevenueExpenseItem
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public decimal SharePercentage { get; set; }
}

public class GetRevenueExpenseQueryHandler : IRequestHandler<GetRevenueExpenseQuery, RevenueExpenseResult>
{
    private readonly IERPDbContext _context;
    public GetRevenueExpenseQueryHandler(IERPDbContext context) => _context = context;

    public async Task<RevenueExpenseResult> Handle(GetRevenueExpenseQuery request, CancellationToken cancellationToken)
    {
        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        var settings = await _context.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

        bool isConfigured = settings != null && (
            !string.IsNullOrWhiteSpace(settings.RevenueExpenseRevenueAccounts) ||
            !string.IsNullOrWhiteSpace(settings.RevenueExpenseExpenseAccounts));

        var accounts = await _context.Accounts.AsNoTracking().ToListAsync(cancellationToken);
        var accountsMap = accounts.ToDictionary(a => a.Id);
        var leafDescendantsMap = AccountingTreeHelper.BuildLeafDescendantsMap(accounts);
        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.UserId, cancellationToken);

        var entryQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate < toDateExclusive);

        if (request.CostCenterId.HasValue)
        {
            var costCenterIds = await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken);
            entryQuery = entryQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));
        }

        var balanceLookup = await entryQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                TotalDebit = g.Sum(l => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount),
                TotalCredit = g.Sum(l => l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount)
            })
            .ToDictionaryAsync(b => b.AccountId, b => (TotalDebit: b.TotalDebit, TotalCredit: b.TotalCredit), cancellationToken);

        List<int> revenueAccountIds;
        List<int> expenseAccountIds;

        if (isConfigured && settings != null)
        {
            revenueAccountIds = ParseIds(settings.RevenueExpenseRevenueAccounts);
            expenseAccountIds = ParseIds(settings.RevenueExpenseExpenseAccounts);
        }
        else
        {
            revenueAccountIds = accounts.Where(a => a.AccountType == AccountType.Revenue && (!a.IsSummary || balanceLookup.ContainsKey(a.Id))).Select(a => a.Id).ToList();
            expenseAccountIds = accounts.Where(a => a.AccountType == AccountType.Expense && (!a.IsSummary || balanceLookup.ContainsKey(a.Id))).Select(a => a.Id).ToList();
        }

        var revenuesList = BuildItemsList(revenueAccountIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, isRevenue: true);
        var totalRevenues = revenuesList.Sum(r => r.Balance);

        var expensesList = BuildItemsList(expenseAccountIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, isRevenue: false);
        var totalExpenses = expensesList.Sum(e => e.Balance);

        foreach (var r in revenuesList)
            r.SharePercentage = totalRevenues > 0 ? (r.Balance / totalRevenues) * 100 : 0;

        foreach (var e in expensesList)
            e.SharePercentage = totalExpenses > 0 ? (e.Balance / totalExpenses) * 100 : 0;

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

    private static List<int> ParseIds(string? commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated)) return new();
        return commaSeparated.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s.Trim(), out var id) ? id : 0)
            .Where(id => id > 0)
            .Distinct()
            .ToList();
    }

    private static List<RevenueExpenseItem> BuildItemsList(
        List<int> accountIds,
        Dictionary<int, (decimal TotalDebit, decimal TotalCredit)> balanceLookup,
        Dictionary<int, Account> accountsMap,
        Dictionary<int, List<int>> leafDescendantsMap,
        HashSet<int>? allowedIds,
        bool isRevenue)
    {
        var resultList = new List<RevenueExpenseItem>();

        foreach (var accId in accountIds)
        {
            if (!accountsMap.TryGetValue(accId, out var acc)) continue;

            var idsToAggregate = acc.IsSummary
                ? (leafDescendantsMap.TryGetValue(acc.Id, out var desc) ? desc.Concat(new[] { accId }).ToList() : new List<int> { accId })
                : new List<int> { accId };

            decimal balanceSum = 0m;
            bool hasAllowed = false;

            foreach (var id in idsToAggregate.Distinct())
            {
                if (allowedIds != null && !allowedIds.Contains(id)) continue;
                hasAllowed = true;

                if (balanceLookup.TryGetValue(id, out var bal))
                {
                    decimal net = isRevenue ? (bal.TotalCredit - bal.TotalDebit) : (bal.TotalDebit - bal.TotalCredit);
                    balanceSum += net;
                }
            }

            if (hasAllowed && (balanceSum != 0 || !acc.IsSummary))
            {
                resultList.Add(new RevenueExpenseItem
                {
                    AccountId = acc.Id,
                    AccountCode = acc.AccountCode,
                    AccountNameAr = acc.AccountNameAr,
                    AccountNameEn = acc.AccountNameEn,
                    Balance = balanceSum
                });
            }
        }

        return resultList;
    }
}
