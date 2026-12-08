using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Sales.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Customers;

public enum AgingMode { Invoice, Balance }

public class GetCustomerAgingQuery : IRequest<CustomerAgingResult>
{
    public DateTime AsOfDate { get; set; } = DateTime.Today;
    public AgingMode Mode { get; set; } = AgingMode.Invoice;
    public int? CategoryId { get; set; }
    public string? UserId { get; set; }
}

public class CustomerAgingRow
{
    public int CustomerId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public decimal Total { get; set; }
    public decimal Current { get; set; }      // 0-30 days
    public decimal Days30 { get; set; }       // 31-60 days
    public decimal Days60 { get; set; }       // 61-90 days
    public decimal Days90 { get; set; }       // 91-120 days
    public decimal Over120 { get; set; }      // > 120 days
}

public class CustomerAgingResult
{
    public AgingMode Mode { get; set; }
    public DateTime AsOfDate { get; set; }
    public List<CustomerAgingRow> Rows { get; set; } = new();
    public decimal TotalAll => Rows.Sum(r => r.Total);
    public decimal TotalCurrent => Rows.Sum(r => r.Current);
    public decimal TotalDays30 => Rows.Sum(r => r.Days30);
    public decimal TotalDays60 => Rows.Sum(r => r.Days60);
    public decimal TotalDays90 => Rows.Sum(r => r.Days90);
    public decimal TotalOver120 => Rows.Sum(r => r.Over120);
}

public class GetCustomerAgingQueryHandler : IRequestHandler<GetCustomerAgingQuery, CustomerAgingResult>
{
    private readonly IERPDbContext _context;
    public GetCustomerAgingQueryHandler(IERPDbContext context) => _context = context;

    public async Task<CustomerAgingResult> Handle(GetCustomerAgingQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate.Date;
        var asOfExclusive = AccountingTreeHelper.EndOfDayExclusive(asOfDate);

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
        var rows = new List<CustomerAgingRow>();

        if (!customerIds.Any())
        {
            return new CustomerAgingResult { Mode = request.Mode, AsOfDate = asOfDate, Rows = rows };
        }

        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, asOfDate, cancellationToken);

        if (request.Mode == AgingMode.Invoice)
        {
            // Historical-aware invoice aging: include non-cancelled invoices up to AsOfDate,
            // plus reverse any payments settled AFTER AsOfDate back onto their invoices (LIFO) if needed,
            // or start from RemainingAmount + post-AsOfDate customer credits.
            var invoices = await _context.SalesInvoices
                .AsNoTracking()
                .Where(i => customerIds.Contains(i.CustomerId)
                         && i.Status != SalesInvoiceStatus.Cancelled
                         && i.Status != SalesInvoiceStatus.Draft
                         && i.InvoiceDate < asOfExclusive)
                .OrderByDescending(i => i.InvoiceDate)
                .ToListAsync(cancellationToken);

            // Any credit receipts recorded in JE after AsOfDate would have reduced RemainingAmount since AsOfDate
            var postAsOfCredits = await _context.JournalEntryLines
                .AsNoTracking()
                .Where(l => l.CustomerId.HasValue && customerIds.Contains(l.CustomerId.Value)
                         && l.JournalEntry.Status == JournalEntryStatus.Posted
                         && l.JournalEntry.EntryDate >= asOfExclusive
                         && (l.BaseCreditAmount > 0 || l.CreditAmount > 0))
                .GroupBy(l => l.CustomerId!.Value)
                .Select(g => new
                {
                    CustomerId = g.Key,
                    Credits = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
                })
                .ToDictionaryAsync(x => x.CustomerId, x => x.Credits, cancellationToken);

            foreach (var customer in customers)
            {
                var customerInvoices = invoices.Where(i => i.CustomerId == customer.Id).ToList();
                if (!customerInvoices.Any()) continue;

                decimal postPaymentsToRestore = postAsOfCredits.TryGetValue(customer.Id, out var cVal) ? cVal : 0m;
                var row = new CustomerAgingRow
                {
                    CustomerId = customer.Id,
                    Code = customer.Code,
                    NameAr = customer.NameAr,
                    CategoryName = customer.Category?.NameAr
                };

                foreach (var inv in customerInvoices)
                {
                    decimal historicalUnpaid = inv.RemainingAmount;
                    decimal maxRestorable = Math.Max(0, inv.TotalAmount - inv.PaidAmount - inv.RemainingAmount);
                    if (postPaymentsToRestore > 0 && maxRestorable > 0)
                    {
                        decimal restore = Math.Min(postPaymentsToRestore, maxRestorable);
                        historicalUnpaid += restore;
                        postPaymentsToRestore -= restore;
                    }

                    if (historicalUnpaid <= 0) continue;

                    int ageDays = Math.Max(0, (asOfDate - inv.InvoiceDate.Date).Days);
                    AddToBucket(row, ageDays, historicalUnpaid);
                }

                row.Total = row.Current + row.Days30 + row.Days60 + row.Days90 + row.Over120;
                if (row.Total > 0) rows.Add(row);
            }
        }
        else
        {
            // FIFO GL Balance-Based aging using Posted JournalEntryLines + dedicated opening balances
            var openingMap = await PartySubledgerHelper.GetDedicatedCustomerOpeningBalancesAsync(
                _context, customers, asOfDate, null, cancellationToken);

            var postedLinesQuery = _context.JournalEntryLines
                .AsNoTracking()
                .Include(l => l.JournalEntry)
                .Where(l => l.CustomerId.HasValue && customerIds.Contains(l.CustomerId.Value)
                         && l.JournalEntry.Status == JournalEntryStatus.Posted
                         && !excludedOpeningJeIds.Contains(l.JournalEntryId)
                         && l.JournalEntry.EntryDate < asOfExclusive);

            if (baselineStart.HasValue)
                postedLinesQuery = postedLinesQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

            var postedLines = await postedLinesQuery
                .OrderBy(l => l.JournalEntry.EntryDate)
                .ThenBy(l => l.Id)
                .Select(l => new
                {
                    CustomerId = l.CustomerId!.Value,
                    Date = l.JournalEntry.EntryDate,
                    Debit = l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount,
                    Credit = l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount
                })
                .ToListAsync(cancellationToken);

            var linesByCustomer = postedLines.GroupBy(l => l.CustomerId).ToDictionary(g => g.Key, g => g.ToList());

            foreach (var customer in customers)
            {
                var debits = new List<(DateTime Date, decimal Amount)>();
                decimal totalCredits = 0m;

                if (openingMap.TryGetValue(customer.Id, out var ob))
                {
                    decimal netOb = ob.Debit - ob.Credit;
                    if (netOb > 0) debits.Add((DateTime.MinValue, netOb));
                    else if (netOb < 0) totalCredits += Math.Abs(netOb);
                }

                if (linesByCustomer.TryGetValue(customer.Id, out var cLines))
                {
                    foreach (var l in cLines)
                    {
                        if (l.Debit > 0) debits.Add((l.Date.Date, l.Debit));
                        if (l.Credit > 0) totalCredits += l.Credit;
                    }
                }

                var row = new CustomerAgingRow
                {
                    CustomerId = customer.Id,
                    Code = customer.Code,
                    NameAr = customer.NameAr,
                    CategoryName = customer.Category?.NameAr
                };

                // Consume credits against oldest debits first (FIFO)
                foreach (var d in debits)
                {
                    if (totalCredits >= d.Amount)
                    {
                        totalCredits -= d.Amount;
                        continue;
                    }

                    decimal unpaid = d.Amount - totalCredits;
                    totalCredits = 0m;

                    int ageDays = d.Date == DateTime.MinValue ? 999 : Math.Max(0, (asOfDate - d.Date).Days);
                    AddToBucket(row, ageDays, unpaid);
                }

                row.Total = row.Current + row.Days30 + row.Days60 + row.Days90 + row.Over120;
                if (row.Total > 0) rows.Add(row);
            }
        }

        return new CustomerAgingResult
        {
            Mode = request.Mode,
            AsOfDate = asOfDate,
            Rows = rows.OrderBy(r => r.Code).ToList()
        };
    }

    private static void AddToBucket(CustomerAgingRow row, int ageDays, decimal amount)
    {
        if (ageDays <= 30) row.Current += amount;
        else if (ageDays <= 60) row.Days30 += amount;
        else if (ageDays <= 90) row.Days60 += amount;
        else if (ageDays <= 120) row.Days90 += amount;
        else row.Over120 += amount;
    }
}
