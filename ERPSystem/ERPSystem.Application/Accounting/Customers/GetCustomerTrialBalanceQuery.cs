using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Customers;

public class GetCustomerTrialBalanceQuery : IRequest<List<CustomerTrialBalanceRow>>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public int? CategoryId { get; set; }
    public string? UserId { get; set; }
}

public class CustomerTrialBalanceRow
{
    public int CustomerId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public decimal OpeningDebit { get; set; }
    public decimal OpeningCredit { get; set; }
    public decimal PeriodDebit { get; set; }
    public decimal PeriodCredit { get; set; }
    public decimal ClosingDebit => Math.Max(0, OpeningDebit - OpeningCredit + PeriodDebit - PeriodCredit);
    public decimal ClosingCredit => Math.Max(0, OpeningCredit - OpeningDebit + PeriodCredit - PeriodDebit);
}

public class GetCustomerTrialBalanceQueryHandler : IRequestHandler<GetCustomerTrialBalanceQuery, List<CustomerTrialBalanceRow>>
{
    private readonly IERPDbContext _context;
    public GetCustomerTrialBalanceQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<CustomerTrialBalanceRow>> Handle(GetCustomerTrialBalanceQuery request, CancellationToken cancellationToken)
    {
        var customersQuery = _context.Customers
            .AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Account)
            .AsQueryable();

        if (request.CategoryId.HasValue)
            customersQuery = customersQuery.Where(c => c.CategoryId == request.CategoryId);

        customersQuery = PartySubledgerHelper.ApplyCustomerRls(customersQuery, _context, request.UserId);

        var customers = await customersQuery.ToListAsync(cancellationToken);
        var customerIds = customers.Select(c => c.Id).ToList();

        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);
        List<int>? ccIds = request.CostCenterId.HasValue
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken)
            : null;

        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, fromDate, cancellationToken);

        var openingDict = new Dictionary<int, (decimal Debit, decimal Credit)>();
        if (!baselineStart.HasValue || fromDate > baselineStart.Value)
        {
            var openingLinesQuery = _context.JournalEntryLines
                .AsNoTracking()
                .Where(l => l.CustomerId != null && customerIds.Contains(l.CustomerId.Value)
                         && l.JournalEntry.Status == JournalEntryStatus.Posted
                         && !excludedOpeningJeIds.Contains(l.JournalEntryId)
                         && l.JournalEntry.EntryDate < fromDate);

            if (baselineStart.HasValue)
                openingLinesQuery = openingLinesQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

            if (ccIds != null)
                openingLinesQuery = openingLinesQuery.Where(l => l.CostCenterId.HasValue && ccIds.Contains(l.CostCenterId.Value));

            var openingRows = await openingLinesQuery
                .GroupBy(l => l.CustomerId!.Value)
                .Select(g => new
                {
                    CustomerId = g.Key,
                    Debit = g.Sum(l => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount),
                    Credit = g.Sum(l => l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount)
                })
                .ToListAsync(cancellationToken);

            foreach (var r in openingRows)
                openingDict[r.CustomerId] = (r.Debit, r.Credit);
        }

        var periodLinesQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.CustomerId != null && customerIds.Contains(l.CustomerId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && !excludedOpeningJeIds.Contains(l.JournalEntryId)
                     && l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate < toDateExclusive);

        if (ccIds != null)
            periodLinesQuery = periodLinesQuery.Where(l => l.CostCenterId.HasValue && ccIds.Contains(l.CostCenterId.Value));

        var periodDict = await periodLinesQuery
            .GroupBy(l => l.CustomerId!.Value)
            .Select(g => new
            {
                CustomerId = g.Key,
                Debit = g.Sum(l => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount),
                Credit = g.Sum(l => l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount)
            })
            .ToDictionaryAsync(x => x.CustomerId, cancellationToken);

        var dedicatedOpeningMap = await PartySubledgerHelper.GetDedicatedCustomerOpeningBalancesAsync(
            _context, customers, fromDate, request.CostCenterId, cancellationToken);

        return customers
            .Select(c =>
            {
                var hasOb = openingDict.TryGetValue(c.Id, out var ob);
                var pb = periodDict.TryGetValue(c.Id, out var p) ? p : null;

                decimal netOpen = (hasOb ? ob.Debit : 0m) - (hasOb ? ob.Credit : 0m);
                if (dedicatedOpeningMap.TryGetValue(c.Id, out var dob))
                    netOpen += dob.Debit - dob.Credit;

                return new CustomerTrialBalanceRow
                {
                    CustomerId = c.Id,
                    Code = c.Code,
                    NameAr = c.NameAr,
                    CategoryName = c.Category?.NameAr,
                    OpeningDebit = netOpen > 0 ? netOpen : 0m,
                    OpeningCredit = netOpen < 0 ? Math.Abs(netOpen) : 0m,
                    PeriodDebit = pb?.Debit ?? 0m,
                    PeriodCredit = pb?.Credit ?? 0m
                };
            })
            .Where(r => r.OpeningDebit != 0 || r.OpeningCredit != 0 || r.PeriodDebit != 0 || r.PeriodCredit != 0)
            .OrderBy(r => r.Code)
            .ToList();
    }
}
