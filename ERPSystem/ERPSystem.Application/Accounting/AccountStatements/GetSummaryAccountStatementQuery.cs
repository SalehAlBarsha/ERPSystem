using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.AccountStatements;

public class GetSummaryAccountStatementQuery : IRequest<SummaryAccountStatementResult>
{
    public int? ParentAccountId { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public bool IncludeZeroBalance { get; set; } = false;
    public string? CurrentUserId { get; set; }
}

public class SummaryAccountStatementRow
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public AccountType AccountType { get; set; }
    public int AccountNature { get; set; }
    public int Level { get; set; }
    public bool IsSummary { get; set; }
    public int MovementCount { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal PeriodDebit { get; set; }
    public decimal PeriodCredit { get; set; }
    public decimal ClosingBalance { get; set; }
}

public class SummaryAccountStatementResult
{
    public int? ParentAccountId { get; set; }
    public string? ParentAccountCode { get; set; }
    public string? ParentAccountNameAr { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public List<SummaryAccountStatementRow> Rows { get; set; } = new();
    public decimal TotalOpeningDebit { get; set; }
    public decimal TotalOpeningCredit { get; set; }
    public decimal TotalPeriodDebit { get; set; }
    public decimal TotalPeriodCredit { get; set; }
    public decimal TotalClosingDebit { get; set; }
    public decimal TotalClosingCredit { get; set; }
}

public class GetSummaryAccountStatementQueryHandler : IRequestHandler<GetSummaryAccountStatementQuery, SummaryAccountStatementResult>
{
    private readonly IERPDbContext _context;
    public GetSummaryAccountStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<SummaryAccountStatementResult> Handle(GetSummaryAccountStatementQuery request, CancellationToken cancellationToken)
    {
        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        var allAccounts = await _context.Accounts
            .AsNoTracking()
            .OrderBy(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.CurrentUserId, cancellationToken);

        var parentAcc = request.ParentAccountId.HasValue
            ? allAccounts.FirstOrDefault(a => a.Id == request.ParentAccountId.Value)
              ?? throw new Exception("الحساب الأب المحدد غير موجود.")
            : null;

        List<int> scopeAccountIds;
        if (parentAcc != null)
        {
            scopeAccountIds = AccountingTreeHelper.GetAccountAndDescendantIds(allAccounts, parentAcc.Id);
        }
        else
        {
            scopeAccountIds = allAccounts.Select(a => a.Id).ToList();
        }

        var scopeLeafAccounts = allAccounts
            .Where(a => !a.IsSummary && scopeAccountIds.Contains(a.Id))
            .Where(a => allowedIds == null || allowedIds.Contains(a.Id))
            .ToList();

        var scopeLeafIds = scopeLeafAccounts.Select(a => a.Id).ToHashSet();

        List<int>? costCenterIds = request.CostCenterId.HasValue
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken)
            : null;

        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, fromDate, cancellationToken);
        var openingMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, scopeLeafAccounts, fromDate, costCenterIds, cancellationToken);
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);

        var baseQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => scopeLeafIds.Contains(l.AccountId) && l.JournalEntry.Status == JournalEntryStatus.Posted);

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
                Count = g.Count(),
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        var rows = new List<SummaryAccountStatementRow>();
        decimal totOpenD = 0m, totOpenC = 0m, totPerD = 0m, totPerC = 0m, totCloseD = 0m, totCloseC = 0m;

        foreach (var acc in scopeLeafAccounts)
        {
            var ob = openingMap.TryGetValue(acc.Id, out var o) ? o : (0m, 0m);
            var prior = priorLookup.TryGetValue(acc.Id, out var pr) ? (pr.Debit, pr.Credit) : (0m, 0m);
            var per = periodLookup.TryGetValue(acc.Id, out var pe) ? (pe.Debit, pe.Credit, pe.Count) : (0m, 0m, 0);

            decimal openNet = (ob.Item1 + prior.Item1) - (ob.Item2 + prior.Item2);
            decimal closeNet = openNet + per.Item1 - per.Item2;

            if (!request.IncludeZeroBalance && openNet == 0 && per.Item1 == 0 && per.Item2 == 0 && closeNet == 0)
                continue;

            rows.Add(new SummaryAccountStatementRow
            {
                AccountId = acc.Id,
                AccountCode = acc.AccountCode,
                AccountNameAr = acc.AccountNameAr,
                AccountType = acc.AccountType,
                AccountNature = (int)acc.AccountNature,
                Level = acc.Level,
                IsSummary = acc.IsSummary,
                MovementCount = per.Item3,
                OpeningBalance = openNet,
                PeriodDebit = per.Item1,
                PeriodCredit = per.Item2,
                ClosingBalance = closeNet
            });

            if (openNet > 0) totOpenD += openNet; else totOpenC += Math.Abs(openNet);
            totPerD += per.Item1;
            totPerC += per.Item2;
            if (closeNet > 0) totCloseD += closeNet; else totCloseC += Math.Abs(closeNet);
        }

        return new SummaryAccountStatementResult
        {
            ParentAccountId = parentAcc?.Id,
            ParentAccountCode = parentAcc?.AccountCode,
            ParentAccountNameAr = parentAcc?.AccountNameAr,
            FromDate = fromDate,
            ToDate = request.ToDate.Date,
            Rows = rows,
            TotalOpeningDebit = totOpenD,
            TotalOpeningCredit = totOpenC,
            TotalPeriodDebit = totPerD,
            TotalPeriodCredit = totPerC,
            TotalClosingDebit = totCloseD,
            TotalClosingCredit = totCloseC
        };
    }
}
