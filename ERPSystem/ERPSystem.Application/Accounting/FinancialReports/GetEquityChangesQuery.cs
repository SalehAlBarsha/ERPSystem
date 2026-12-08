using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetEquityChangesQuery : IRequest<EquityChangesResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public string? UserId { get; set; }
}

public class EquityChangeRow
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal OpeningBalance { get; set; }
    public decimal Additions { get; set; }
    public decimal Deductions { get; set; }
    public decimal ClosingBalance => OpeningBalance + Additions - Deductions;
}

public class EquityChangesResult
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public List<EquityChangeRow> Rows { get; set; } = new();
    public decimal CurrentPeriodNetIncome { get; set; }
    public decimal TotalOpeningBalance { get; set; }
    public decimal TotalAdditions { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalClosingBalance { get; set; }
}

public class GetEquityChangesQueryHandler : IRequestHandler<GetEquityChangesQuery, EquityChangesResult>
{
    private readonly IERPDbContext _context;
    public GetEquityChangesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<EquityChangesResult> Handle(GetEquityChangesQuery request, CancellationToken cancellationToken)
    {
        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        var accounts = await _context.Accounts
            .AsNoTracking()
            .Where(a => !a.IsSummary)
            .OrderBy(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedIds != null)
            accounts = accounts.Where(a => allowedIds.Contains(a.Id)).ToList();

        var equityAccounts = accounts.Where(a => a.AccountType == AccountType.Equity).ToList();
        var equityIds = equityAccounts.Select(a => a.Id).ToHashSet();
        var pnlIds = accounts
            .Where(a => a.AccountType == AccountType.Revenue || a.AccountType == AccountType.Expense)
            .Select(a => a.Id)
            .ToHashSet();

        List<int>? costCenterIds = request.CostCenterId.HasValue
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken)
            : null;

        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, fromDate, cancellationToken);
        var openingMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, equityAccounts, fromDate, costCenterIds, cancellationToken);
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);

        var linesQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted);

        if (excludedOpeningJeIds.Any())
            linesQuery = linesQuery.Where(l => !excludedOpeningJeIds.Contains(l.JournalEntryId));

        if (costCenterIds != null)
            linesQuery = linesQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));

        var priorQuery = linesQuery.Where(l => equityIds.Contains(l.AccountId) && l.JournalEntry.EntryDate < fromDate);
        if (baselineStart.HasValue)
            priorQuery = priorQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        var priorEquity = await priorQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        var closingEntryIds = await _context.FiscalYears
            .AsNoTracking()
            .Where(y => y.ClosingJournalEntryId.HasValue)
            .Select(y => y.ClosingJournalEntryId!.Value)
            .ToListAsync(cancellationToken);

        var periodEquity = await linesQuery
            .Where(l => equityIds.Contains(l.AccountId)
                     && l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate < toDateExclusive)
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        // Compute Net Income during period excluding closing entries (so closed years aren't counted twice)
        var periodPnl = await linesQuery
            .Where(l => pnlIds.Contains(l.AccountId)
                     && l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate < toDateExclusive
                     && !closingEntryIds.Contains(l.JournalEntryId))
            .GroupBy(l => 1)
            .Select(g => new
            {
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount),
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        decimal periodNetIncome = (periodPnl?.Credit ?? 0m) - (periodPnl?.Debit ?? 0m);

        // If any closing JE occurred inside FromDate..ToDate, show its transfer out of unclosed NI cleanly by noting closing in equity additions
        bool closingOccurredInPeriod = await _context.JournalEntries
            .AsNoTracking()
            .AnyAsync(j => closingEntryIds.Contains(j.Id) && j.EntryDate >= fromDate && j.EntryDate < toDateExclusive, cancellationToken);

        decimal unclosedNetIncome = closingOccurredInPeriod ? 0m : periodNetIncome;

        var rows = new List<EquityChangeRow>();
        foreach (var acc in equityAccounts)
        {
            var ob = openingMap.TryGetValue(acc.Id, out var o) ? o : (0m, 0m);
            var prior = priorEquity.TryGetValue(acc.Id, out var pr) ? (pr.Debit, pr.Credit) : (0m, 0m);
            var per = periodEquity.TryGetValue(acc.Id, out var pe) ? (pe.Debit, pe.Credit) : (0m, 0m);

            decimal openBal = (ob.Item2 + prior.Item2) - (ob.Item1 + prior.Item1);
            if (openBal == 0 && per.Item2 == 0 && per.Item1 == 0) continue;

            rows.Add(new EquityChangeRow
            {
                AccountId = acc.Id,
                AccountCode = acc.AccountCode,
                AccountNameAr = acc.AccountNameAr,
                OpeningBalance = openBal,
                Additions = per.Item2,
                Deductions = per.Item1
            });
        }

        return new EquityChangesResult
        {
            FromDate = fromDate,
            ToDate = request.ToDate.Date,
            Rows = rows,
            CurrentPeriodNetIncome = unclosedNetIncome,
            TotalOpeningBalance = rows.Sum(r => r.OpeningBalance),
            TotalAdditions = rows.Sum(r => r.Additions) + (unclosedNetIncome > 0 ? unclosedNetIncome : 0m),
            TotalDeductions = rows.Sum(r => r.Deductions) + (unclosedNetIncome < 0 ? Math.Abs(unclosedNetIncome) : 0m),
            TotalClosingBalance = rows.Sum(r => r.ClosingBalance) + unclosedNetIncome
        };
    }
}
