using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetTrialBalanceQuery : IRequest<TrialBalanceResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public string? UserId { get; set; }
}

public class TrialBalanceResult
{
    public List<TrialBalanceLine> Lines { get; set; } = new();
    public decimal TotalOpeningDebit { get; set; }
    public decimal TotalOpeningCredit { get; set; }
    public decimal TotalPeriodDebit { get; set; }
    public decimal TotalPeriodCredit { get; set; }
    public decimal TotalClosingDebit { get; set; }
    public decimal TotalClosingCredit { get; set; }
    public bool HasUnbalancedOpeningBalances { get; set; }
    public decimal OpeningDifference { get; set; }
}

public class TrialBalanceLine
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public int Level { get; set; }
    public bool IsSummary { get; set; }
    public AccountType AccountType { get; set; }

    public decimal OpeningDebit { get; set; }
    public decimal OpeningCredit { get; set; }
    public decimal PeriodDebit { get; set; }
    public decimal PeriodCredit { get; set; }
    public decimal ClosingDebit { get; set; }
    public decimal ClosingCredit { get; set; }
}

public class GetTrialBalanceQueryHandler : IRequestHandler<GetTrialBalanceQuery, TrialBalanceResult>
{
    private readonly IERPDbContext _context;
    public GetTrialBalanceQueryHandler(IERPDbContext context) => _context = context;

    public async Task<TrialBalanceResult> Handle(GetTrialBalanceQuery request, CancellationToken cancellationToken)
    {
        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        var accounts = await _context.Accounts
            .AsNoTracking()
            .OrderBy(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.UserId, cancellationToken);

        List<int>? costCenterIds = request.CostCenterId.HasValue
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken)
            : null;

        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, fromDate, cancellationToken);
        var openingTableMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, accounts, fromDate, costCenterIds, cancellationToken);
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);

        var baseQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted);

        if (excludedOpeningJeIds.Any())
            baseQuery = baseQuery.Where(l => !excludedOpeningJeIds.Contains(l.JournalEntryId));

        if (costCenterIds != null)
            baseQuery = baseQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));

        var priorQuery = baseQuery.Where(l => l.JournalEntry.EntryDate < fromDate);
        if (baselineStart.HasValue)
            priorQuery = priorQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        var priorLookup = await priorQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        var periodLookup = await baseQuery
            .Where(l => l.JournalEntry.EntryDate >= fromDate && l.JournalEntry.EntryDate < toDateExclusive)
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        // Compute direct account balances first (including legacy direct postings on summary accounts if any)
        var leafMetrics = new Dictionary<int, (decimal OpenD, decimal OpenC, decimal PerD, decimal PerC, decimal CloseD, decimal CloseC)>();
        foreach (var acc in accounts.Where(a => !a.IsSummary || openingTableMap.ContainsKey(a.Id) || priorLookup.ContainsKey(a.Id) || periodLookup.ContainsKey(a.Id)))
        {
            if (allowedIds != null && !allowedIds.Contains(acc.Id)) continue;

            var ob = openingTableMap.TryGetValue(acc.Id, out var o) ? o : (0m, 0m);
            var prior = priorLookup.TryGetValue(acc.Id, out var pr) ? (pr.Debit, pr.Credit) : (0m, 0m);
            var period = periodLookup.TryGetValue(acc.Id, out var pe) ? (pe.Debit, pe.Credit) : (0m, 0m);

            decimal netOpen = (ob.Item1 + prior.Item1) - (ob.Item2 + prior.Item2);
            decimal openD = netOpen > 0 ? netOpen : 0m;
            decimal openC = netOpen < 0 ? Math.Abs(netOpen) : 0m;

            decimal perD = period.Item1;
            decimal perC = period.Item2;

            decimal netClose = (openD - openC) + (perD - perC);
            decimal closeD = netClose > 0 ? netClose : 0m;
            decimal closeC = netClose < 0 ? Math.Abs(netClose) : 0m;

            if (!acc.IsSummary || openD != 0 || openC != 0 || perD != 0 || perC != 0 || closeD != 0 || closeC != 0)
                leafMetrics[acc.Id] = (openD, openC, perD, perC, closeD, closeC);
        }

        var leafDescendantsMap = AccountingTreeHelper.BuildLeafDescendantsMap(accounts);
        var result = new TrialBalanceResult();

        foreach (var acc in accounts)
        {
            decimal openD = 0m, openC = 0m, perD = 0m, perC = 0m, closeD = 0m, closeC = 0m;
            bool includeRow = false;

            if (acc.IsSummary)
            {
                if (leafDescendantsMap.TryGetValue(acc.Id, out var leafIds))
                {
                    foreach (var lid in leafIds)
                    {
                        if (leafMetrics.TryGetValue(lid, out var lm))
                        {
                            openD += lm.OpenD;
                            openC += lm.OpenC;
                            perD += lm.PerD;
                            perC += lm.PerC;
                            closeD += lm.CloseD;
                            closeC += lm.CloseC;
                        }
                    }
                }
                if (leafMetrics.TryGetValue(acc.Id, out var ownLm))
                {
                    openD += ownLm.OpenD;
                    openC += ownLm.OpenC;
                    perD += ownLm.PerD;
                    perC += ownLm.PerC;
                    closeD += ownLm.CloseD;
                    closeC += ownLm.CloseC;
                    result.TotalOpeningDebit += ownLm.OpenD;
                    result.TotalOpeningCredit += ownLm.OpenC;
                    result.TotalPeriodDebit += ownLm.PerD;
                    result.TotalPeriodCredit += ownLm.PerC;
                    result.TotalClosingDebit += ownLm.CloseD;
                    result.TotalClosingCredit += ownLm.CloseC;
                }
                includeRow = openD != 0 || openC != 0 || perD != 0 || perC != 0 || closeD != 0 || closeC != 0;
            }
            else if (leafMetrics.TryGetValue(acc.Id, out var lm))
            {
                (openD, openC, perD, perC, closeD, closeC) = lm;
                includeRow = openD != 0 || openC != 0 || perD != 0 || perC != 0 || closeD != 0 || closeC != 0;

                if (includeRow)
                {
                    result.TotalOpeningDebit += openD;
                    result.TotalOpeningCredit += openC;
                    result.TotalPeriodDebit += perD;
                    result.TotalPeriodCredit += perC;
                    result.TotalClosingDebit += closeD;
                    result.TotalClosingCredit += closeC;
                }
            }

            if (includeRow)
            {
                result.Lines.Add(new TrialBalanceLine
                {
                    AccountId = acc.Id,
                    AccountCode = acc.AccountCode,
                    AccountNameAr = acc.AccountNameAr,
                    AccountNameEn = acc.AccountNameEn,
                    Level = acc.Level,
                    IsSummary = acc.IsSummary,
                    AccountType = acc.AccountType,
                    OpeningDebit = openD,
                    OpeningCredit = openC,
                    PeriodDebit = perD,
                    PeriodCredit = perC,
                    ClosingDebit = closeD,
                    ClosingCredit = closeC
                });
            }
        }

        result.OpeningDifference = result.TotalOpeningDebit - result.TotalOpeningCredit;
        result.HasUnbalancedOpeningBalances = Math.Abs(result.OpeningDifference) >= 0.01m;

        return result;
    }
}
