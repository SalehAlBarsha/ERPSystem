using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.AccountStatements;

public class GetMultiAccountCostCenterStatementQuery : IRequest<MultiAccountCostCenterStatementResult>
{
    public int CostCenterId { get; set; }
    public List<int> AccountIds { get; set; } = new();
    public bool IncludeChildCostCenters { get; set; } = true;
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string? CurrentUserId { get; set; }
}

public class CostCenterAccountSummaryRow
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal OpeningBalance { get; set; }
    public decimal PeriodDebit { get; set; }
    public decimal PeriodCredit { get; set; }
    public decimal ClosingBalance { get; set; }
    public int LineCount { get; set; }
}

public class CostCenterStatementLine
{
    public DateTime Date { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public int EntryId { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string CostCenterName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string? PartyName { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningBalance { get; set; }
}

public class MultiAccountCostCenterStatementResult
{
    public int CostCenterId { get; set; }
    public string CostCenterCode { get; set; } = string.Empty;
    public string CostCenterNameAr { get; set; } = string.Empty;
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }

    public decimal OpeningBalance { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public decimal ClosingBalance { get; set; }

    public List<CostCenterAccountSummaryRow> AccountSummaries { get; set; } = new();
    public List<CostCenterStatementLine> Lines { get; set; } = new();
}

public class GetMultiAccountCostCenterStatementQueryHandler
    : IRequestHandler<GetMultiAccountCostCenterStatementQuery, MultiAccountCostCenterStatementResult>
{
    private readonly IERPDbContext _context;
    public GetMultiAccountCostCenterStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<MultiAccountCostCenterStatementResult> Handle(GetMultiAccountCostCenterStatementQuery request, CancellationToken cancellationToken)
    {
        var costCenter = await _context.CostCenters
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CostCenterId, cancellationToken)
            ?? throw new Exception("مركز التكلفة غير موجود.");

        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        var costCenterIds = request.IncludeChildCostCenters
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId, cancellationToken)
            : new List<int> { request.CostCenterId };

        var allAccounts = await _context.Accounts
            .AsNoTracking()
            .OrderBy(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.CurrentUserId, cancellationToken);

        HashSet<int> targetLeafIds;
        if (request.AccountIds != null && request.AccountIds.Any())
        {
            var leafMap = AccountingTreeHelper.BuildLeafDescendantsMap(allAccounts);
            var accountsMap = allAccounts.ToDictionary(a => a.Id);
            targetLeafIds = new HashSet<int>();

            foreach (var reqAccId in request.AccountIds.Distinct())
            {
                if (!accountsMap.TryGetValue(reqAccId, out var acc)) continue;
                if (acc.IsSummary)
                {
                    if (leafMap.TryGetValue(acc.Id, out var desc))
                    {
                        foreach (var d in desc)
                            targetLeafIds.Add(d);
                    }
                }
                else
                {
                    targetLeafIds.Add(acc.Id);
                }
            }
        }
        else
        {
            targetLeafIds = allAccounts.Where(a => !a.IsSummary).Select(a => a.Id).ToHashSet();
        }

        if (allowedIds != null)
            targetLeafIds.IntersectWith(allowedIds);

        if (!targetLeafIds.Any())
            throw new Exception("لا توجد حسابات فرعية متاحة أو محددة للبحث.");

        var scopeAccounts = allAccounts.Where(a => targetLeafIds.Contains(a.Id)).ToList();
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, fromDate, cancellationToken);
        var obMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, scopeAccounts, fromDate, costCenterIds, cancellationToken);
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);

        var baseQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => targetLeafIds.Contains(l.AccountId)
                     && l.CostCenterId.HasValue
                     && costCenterIds.Contains(l.CostCenterId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted);

        if (excludedOpeningJeIds.Any())
            baseQuery = baseQuery.Where(l => !excludedOpeningJeIds.Contains(l.JournalEntryId));

        var priorQuery = baseQuery.Where(l => l.JournalEntry.EntryDate < fromDate);
        if (baselineStart.HasValue)
            priorQuery = priorQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        var priorByAcc = await priorQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        var periodLines = await baseQuery
            .Include(l => l.JournalEntry)
            .Include(l => l.Account)
            .Include(l => l.CostCenter)
            .Include(l => l.Customer)
            .Include(l => l.Vendor)
            .Where(l => l.JournalEntry.EntryDate >= fromDate && l.JournalEntry.EntryDate < toDateExclusive)
            .OrderBy(l => l.JournalEntry.EntryDate)
            .ThenBy(l => l.JournalEntry.EntryNumber)
            .ThenBy(l => l.LineOrder)
            .ToListAsync(cancellationToken);

        var sourceLookup = await AccountingTreeHelper.BuildEntrySourceLookupAsync(
            _context, periodLines.Select(l => l.JournalEntry.Id), cancellationToken);

        var periodByAcc = periodLines
            .GroupBy(l => l.AccountId)
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    Count = g.Count(),
                    Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                    Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
                });

        var summaries = new List<CostCenterAccountSummaryRow>();
        decimal totalOpening = 0m;

        foreach (var acc in scopeAccounts)
        {
            var ob = obMap.TryGetValue(acc.Id, out var o) ? o : (0m, 0m);
            var prior = priorByAcc.TryGetValue(acc.Id, out var pr) ? (pr.Debit, pr.Credit) : (0m, 0m);
            var per = periodByAcc.TryGetValue(acc.Id, out var pe) ? (pe.Debit, pe.Credit, pe.Count) : (0m, 0m, 0);

            decimal openBal = (ob.Item1 + prior.Item1) - (ob.Item2 + prior.Item2);
            decimal closeBal = openBal + per.Item1 - per.Item2;

            bool explicitlySelected = request.AccountIds != null && request.AccountIds.Contains(acc.Id);
            if (!explicitlySelected && openBal == 0 && per.Item1 == 0 && per.Item2 == 0)
                continue;

            totalOpening += openBal;
            summaries.Add(new CostCenterAccountSummaryRow
            {
                AccountId = acc.Id,
                AccountCode = acc.AccountCode,
                AccountNameAr = acc.AccountNameAr,
                OpeningBalance = openBal,
                PeriodDebit = per.Item1,
                PeriodCredit = per.Item2,
                ClosingBalance = closeBal,
                LineCount = per.Item3
            });
        }

        decimal running = totalOpening;
        decimal totalDebit = 0m;
        decimal totalCredit = 0m;
        var lines = new List<CostCenterStatementLine>();

        foreach (var l in periodLines)
        {
            decimal debit = l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount;
            decimal credit = l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount;
            totalDebit += debit;
            totalCredit += credit;
            running += debit - credit;

            string source = sourceLookup.TryGetValue(l.JournalEntry.Id, out var src)
                ? src
                : $"قيد يومية ({l.JournalEntry.EntryNumber})";

            lines.Add(new CostCenterStatementLine
            {
                Date = l.JournalEntry.EntryDate,
                EntryNumber = l.JournalEntry.EntryNumber,
                EntryId = l.JournalEntry.Id,
                AccountId = l.AccountId,
                AccountCode = l.Account.AccountCode,
                AccountNameAr = l.Account.AccountNameAr,
                CostCenterName = l.CostCenter?.NameAr ?? costCenter.NameAr,
                Description = string.IsNullOrWhiteSpace(l.Description) ? l.JournalEntry.Description : l.Description,
                Source = source,
                PartyName = l.Customer?.NameAr ?? l.Vendor?.NameAr,
                Debit = debit,
                Credit = credit,
                RunningBalance = running
            });
        }

        return new MultiAccountCostCenterStatementResult
        {
            CostCenterId = costCenter.Id,
            CostCenterCode = costCenter.Code,
            CostCenterNameAr = costCenter.NameAr,
            FromDate = fromDate,
            ToDate = request.ToDate.Date,
            OpeningBalance = totalOpening,
            TotalDebit = totalDebit,
            TotalCredit = totalCredit,
            ClosingBalance = running,
            AccountSummaries = summaries,
            Lines = lines
        };
    }
}
