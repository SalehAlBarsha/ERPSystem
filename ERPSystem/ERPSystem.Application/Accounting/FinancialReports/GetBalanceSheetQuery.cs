using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetBalanceSheetQuery : IRequest<BalanceSheetResult>
{
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public string? UserId { get; set; }
}

public class BalanceSheetResult
{
    public List<BalanceSheetLine> Assets { get; set; } = new();
    public List<BalanceSheetLine> Liabilities { get; set; } = new();
    public List<BalanceSheetLine> Equity { get; set; } = new();

    public decimal TotalAssets { get; set; }
    public decimal TotalLiabilities { get; set; }
    public decimal TotalEquity { get; set; }
    public decimal TotalLiabilitiesAndEquity { get; set; }

    public decimal CurrentPeriodNetIncome { get; set; }
    public decimal UnclosedPriorIncome { get; set; }
    public bool IsBalanced { get; set; }
    public decimal Difference { get; set; }
}

public class BalanceSheetLine
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public int Level { get; set; }
    public bool IsSummary { get; set; }
    public decimal Balance { get; set; }
}

public class GetBalanceSheetQueryHandler : IRequestHandler<GetBalanceSheetQuery, BalanceSheetResult>
{
    private readonly IERPDbContext _context;
    public GetBalanceSheetQueryHandler(IERPDbContext context) => _context = context;

    public async Task<BalanceSheetResult> Handle(GetBalanceSheetQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.ToDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(asOfDate);

        var accounts = await _context.Accounts
            .AsNoTracking()
            .OrderBy(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.UserId, cancellationToken);

        List<int>? costCenterIds = request.CostCenterId.HasValue
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken)
            : null;

        var fiscalYear = await _context.FiscalYears
            .AsNoTracking()
            .Where(y => y.StartDate <= asOfDate && y.EndDate >= asOfDate)
            .FirstOrDefaultAsync(cancellationToken);
        var currentYearStart = fiscalYear?.StartDate.Date ?? new DateTime(asOfDate.Year, 1, 1);

        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, asOfDate, cancellationToken);
        var openingTableMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, accounts, asOfDate, costCenterIds, cancellationToken);
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);

        var baseQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted && l.JournalEntry.EntryDate < toDateExclusive);

        if (excludedOpeningJeIds.Any())
            baseQuery = baseQuery.Where(l => !excludedOpeningJeIds.Contains(l.JournalEntryId));

        if (costCenterIds != null)
            baseQuery = baseQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));

        if (baselineStart.HasValue)
            baseQuery = baseQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        var totalTxByAccount = await baseQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        // Compute current fiscal year Net Income and any unclosed prior-year Net Income
        var pnlAccounts = accounts.Where(a => (a.AccountType == AccountType.Revenue || a.AccountType == AccountType.Expense)
            && (!a.IsSummary || totalTxByAccount.ContainsKey(a.Id) || openingTableMap.ContainsKey(a.Id))).ToList();
        var pnlIds = pnlAccounts
            .Where(a => allowedIds == null || allowedIds.Contains(a.Id))
            .Select(a => a.Id)
            .ToHashSet();

        var currentPnlAgg = await baseQuery
            .Where(l => pnlIds.Contains(l.AccountId) && l.JournalEntry.EntryDate >= currentYearStart)
            .GroupBy(l => 1)
            .Select(g => new
            {
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount),
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        decimal currentPeriodNetIncome = (currentPnlAgg?.Credit ?? 0m) - (currentPnlAgg?.Debit ?? 0m);

        decimal unclosedPriorIncome = 0m;
        if (!baselineStart.HasValue || baselineStart.Value < currentYearStart)
        {
            var priorPnlQuery = baseQuery.Where(l => pnlIds.Contains(l.AccountId) && l.JournalEntry.EntryDate < currentYearStart);
            var priorPnlAgg = await priorPnlQuery
                .GroupBy(l => 1)
                .Select(g => new
                {
                    Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount),
                    Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount)
                })
                .FirstOrDefaultAsync(cancellationToken);

            unclosedPriorIncome = (priorPnlAgg?.Credit ?? 0m) - (priorPnlAgg?.Debit ?? 0m);
        }

        // Include any opening balances mistakenly placed on P&L accounts in AccountField mode
        foreach (var pnlAcc in pnlAccounts.Where(a => pnlIds.Contains(a.Id)))
        {
            if (openingTableMap.TryGetValue(pnlAcc.Id, out var ob))
            {
                unclosedPriorIncome += ob.Credit - ob.Debit;
            }
        }

        // Compute Asset, Liability, Equity leaf balances (plus any legacy direct postings on summary accounts)
        var leafBalances = new Dictionary<int, decimal>();
        foreach (var acc in accounts.Where(a =>
            (a.AccountType == AccountType.Asset || a.AccountType == AccountType.Liability || a.AccountType == AccountType.Equity)
            && (!a.IsSummary || totalTxByAccount.ContainsKey(a.Id) || openingTableMap.ContainsKey(a.Id))))
        {
            if (allowedIds != null && !allowedIds.Contains(acc.Id)) continue;

            var ob = openingTableMap.TryGetValue(acc.Id, out var o) ? o : (0m, 0m);
            var tx = totalTxByAccount.TryGetValue(acc.Id, out var t) ? (t.Debit, t.Credit) : (0m, 0m);

            decimal totalD = ob.Item1 + tx.Item1;
            decimal totalC = ob.Item2 + tx.Item2;

            decimal bal = acc.AccountType == AccountType.Asset ? (totalD - totalC) : (totalC - totalD);
            leafBalances[acc.Id] = bal;
        }

        var leafDescendantsMap = AccountingTreeHelper.BuildLeafDescendantsMap(accounts);
        var result = new BalanceSheetResult
        {
            CurrentPeriodNetIncome = currentPeriodNetIncome,
            UnclosedPriorIncome = unclosedPriorIncome
        };

        void BuildTypeLines(AccountType type, List<BalanceSheetLine> targetList, out decimal total)
        {
            total = 0m;
            foreach (var acc in accounts.Where(a => a.AccountType == type))
            {
                decimal bal = 0m;
                bool hasValue = false;

                if (acc.IsSummary)
                {
                    if (leafDescendantsMap.TryGetValue(acc.Id, out var leafIds))
                    {
                        foreach (var lid in leafIds)
                        {
                            if (leafBalances.TryGetValue(lid, out var lb))
                            {
                                bal += lb;
                                hasValue = true;
                            }
                        }
                    }
                    if (leafBalances.TryGetValue(acc.Id, out var ownDirect))
                    {
                        bal += ownDirect;
                        hasValue = true;
                        total += ownDirect;
                    }
                }
                else if (leafBalances.TryGetValue(acc.Id, out var lb))
                {
                    bal = lb;
                    hasValue = true;
                    total += bal;
                }

                if (hasValue && bal != 0)
                {
                    targetList.Add(new BalanceSheetLine
                    {
                        AccountId = acc.Id,
                        AccountCode = acc.AccountCode,
                        AccountNameAr = acc.AccountNameAr,
                        AccountNameEn = acc.AccountNameEn,
                        Level = acc.Level,
                        IsSummary = acc.IsSummary,
                        Balance = bal
                    });
                }
            }
        }

        BuildTypeLines(AccountType.Asset, result.Assets, out var totalAssets);
        BuildTypeLines(AccountType.Liability, result.Liabilities, out var totalLiabilities);
        BuildTypeLines(AccountType.Equity, result.Equity, out var equityAccountsTotal);

        result.TotalAssets = totalAssets;
        result.TotalLiabilities = totalLiabilities;
        result.TotalEquity = equityAccountsTotal + currentPeriodNetIncome + unclosedPriorIncome;
        result.TotalLiabilitiesAndEquity = result.TotalLiabilities + result.TotalEquity;
        result.Difference = result.TotalAssets - result.TotalLiabilitiesAndEquity;
        result.IsBalanced = Math.Abs(result.Difference) < 0.01m;

        return result;
    }
}
