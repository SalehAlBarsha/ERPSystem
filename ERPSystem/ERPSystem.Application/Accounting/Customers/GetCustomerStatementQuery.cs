using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Customers;

public class GetCustomerStatementQuery : IRequest<CustomerStatementResult>
{
    public int CustomerId { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public string? CurrentUserId { get; set; }
}

public class CustomerStatementLine
{
    public DateTime Date { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningBalance { get; set; }
    public string? CostCenterName { get; set; }
    public string Source { get; set; } = string.Empty;
    public int EntryId { get; set; }
}

public class CustomerStatementResult
{
    public int CustomerId { get; set; }
    public string CustomerCode { get; set; } = string.Empty;
    public string CustomerNameAr { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? CategoryName { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public decimal ClosingBalance { get; set; }
    public List<CustomerStatementLine> Lines { get; set; } = new();
}

public class GetCustomerStatementQueryHandler : IRequestHandler<GetCustomerStatementQuery, CustomerStatementResult>
{
    private readonly IERPDbContext _context;
    public GetCustomerStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<CustomerStatementResult> Handle(GetCustomerStatementQuery request, CancellationToken cancellationToken)
    {
        var customer = await _context.Customers
            .AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Account)
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken)
            ?? throw new Exception("العميل غير موجود.");

        if (!await PartySubledgerHelper.CanAccessCustomerAsync(_context, customer, request.CurrentUserId, cancellationToken))
            throw new UnauthorizedAccessException("ليس لديك صلاحية للوصول إلى كشف حساب هذا العميل.");

        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);
        List<int>? ccIds = request.CostCenterId.HasValue
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken)
            : null;

        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, fromDate, cancellationToken);

        decimal openingBalance = 0m;
        if (!baselineStart.HasValue || fromDate > baselineStart.Value)
        {
            var openingQuery = _context.JournalEntryLines
                .AsNoTracking()
                .Where(l => l.CustomerId == request.CustomerId
                         && l.JournalEntry.Status == JournalEntryStatus.Posted
                         && !excludedOpeningJeIds.Contains(l.JournalEntryId)
                         && l.JournalEntry.EntryDate < fromDate);

            if (baselineStart.HasValue)
                openingQuery = openingQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

            if (ccIds != null)
                openingQuery = openingQuery.Where(l => l.CostCenterId.HasValue && ccIds.Contains(l.CostCenterId.Value));

            var openingAgg = await openingQuery
                .Select(l => new
                {
                    Debit = l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount,
                    Credit = l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount
                })
                .ToListAsync(cancellationToken);

            openingBalance = openingAgg.Sum(l => l.Debit - l.Credit);
        }

        var obMap = await PartySubledgerHelper.GetDedicatedCustomerOpeningBalancesAsync(
            _context, new[] { customer }, fromDate, request.CostCenterId, cancellationToken);
        if (obMap.TryGetValue(customer.Id, out var ob))
        {
            openingBalance += ob.Debit - ob.Credit;
        }

        var periodQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Include(l => l.JournalEntry)
            .Include(l => l.CostCenter)
            .Where(l => l.CustomerId == request.CustomerId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && !excludedOpeningJeIds.Contains(l.JournalEntryId)
                     && l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate < toDateExclusive);

        if (ccIds != null)
            periodQuery = periodQuery.Where(l => l.CostCenterId.HasValue && ccIds.Contains(l.CostCenterId.Value));

        var periodLines = await periodQuery
            .OrderBy(l => l.JournalEntry.EntryDate)
            .ThenBy(l => l.JournalEntry.EntryNumber)
            .ThenBy(l => l.LineOrder)
            .ToListAsync(cancellationToken);

        var entryIds = periodLines.Select(l => l.JournalEntry.Id).Distinct().ToList();
        var vouchers = await _context.Vouchers
            .AsNoTracking()
            .Where(v => v.JournalEntryId.HasValue && entryIds.Contains(v.JournalEntryId.Value))
            .ToListAsync(cancellationToken);
        var voucherLookup = vouchers.GroupBy(v => v.JournalEntryId!.Value).ToDictionary(g => g.Key, g => g.First());

        decimal running = openingBalance;
        decimal totalDebit = 0m;
        decimal totalCredit = 0m;
        var lines = new List<CustomerStatementLine>();

        foreach (var line in periodLines)
        {
            decimal debit = line.BaseDebitAmount != 0 ? line.BaseDebitAmount : line.DebitAmount;
            decimal credit = line.BaseCreditAmount != 0 ? line.BaseCreditAmount : line.CreditAmount;
            totalDebit += debit;
            totalCredit += credit;
            running += debit - credit;

            lines.Add(new CustomerStatementLine
            {
                Date = line.JournalEntry.EntryDate,
                DocumentNumber = line.JournalEntry.EntryNumber,
                Description = string.IsNullOrWhiteSpace(line.Description) ? line.JournalEntry.Description : line.Description,
                Debit = debit,
                Credit = credit,
                RunningBalance = running,
                CostCenterName = line.CostCenter?.NameAr,
                Source = await PartySubledgerHelper.ResolveJournalSourceDescriptionAsync(voucherLookup, line.JournalEntry),
                EntryId = line.JournalEntry.Id
            });
        }

        return new CustomerStatementResult
        {
            CustomerId = customer.Id,
            CustomerCode = customer.Code,
            CustomerNameAr = customer.NameAr,
            Phone = customer.Phone,
            CategoryName = customer.Category?.NameAr,
            OpeningBalance = openingBalance,
            TotalDebit = totalDebit,
            TotalCredit = totalCredit,
            ClosingBalance = running,
            Lines = lines
        };
    }
}
