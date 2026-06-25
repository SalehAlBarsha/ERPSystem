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
        var customersQuery = _context.Customers
            .Include(c => c.Category)
            .Where(c => c.IsActive);

        if (request.CategoryId.HasValue)
            customersQuery = customersQuery.Where(c => c.CategoryId == request.CategoryId);

        if (!string.IsNullOrEmpty(request.UserId))
            customersQuery = customersQuery.Where(c => c.CategoryId != null &&
                _context.UserCustomerCategories.Any(uc => uc.CustomerCategoryId == c.CategoryId && uc.UserId == request.UserId));

        var customers = await customersQuery.ToListAsync(cancellationToken);
        var rows = new List<CustomerAgingRow>();

        if (request.Mode == AgingMode.Invoice)
        {
            // System 1: Invoice-based - from SalesInvoice.RemainingAmount
            var customerIds = customers.Select(c => c.Id).ToList();
            var invoices = await _context.SalesInvoices
                .Include(i => i.Customer)
                .Where(i => customerIds.Contains(i.CustomerId)
                         && i.RemainingAmount > 0
                         && i.Status != SalesInvoiceStatus.Cancelled
                         && i.InvoiceDate <= request.AsOfDate)
                .ToListAsync(cancellationToken);

            foreach (var customer in customers)
            {
                var customerInvoices = invoices.Where(i => i.CustomerId == customer.Id).ToList();
                if (!customerInvoices.Any()) continue;

                var row = new CustomerAgingRow
                {
                    CustomerId = customer.Id,
                    Code = customer.Code,
                    NameAr = customer.NameAr,
                    CategoryName = customer.Category?.NameAr
                };

                foreach (var inv in customerInvoices)
                {
                    int ageDays = (request.AsOfDate - inv.InvoiceDate).Days;
                    if (ageDays <= 30) row.Current += inv.RemainingAmount;
                    else if (ageDays <= 60) row.Days30 += inv.RemainingAmount;
                    else if (ageDays <= 90) row.Days60 += inv.RemainingAmount;
                    else if (ageDays <= 120) row.Days90 += inv.RemainingAmount;
                    else row.Over120 += inv.RemainingAmount;
                }

                row.Total = row.Current + row.Days30 + row.Days60 + row.Days90 + row.Over120;
                if (row.Total > 0) rows.Add(row);
            }
        }
        else
        {
            // System 2: Balance-based - from CustomerLedger
            var customerIds = customers.Select(c => c.Id).ToList();
            var ledgerEntries = await _context.CustomerLedgers
                .Where(l => customerIds.Contains(l.CustomerId) && l.TransactionDate <= request.AsOfDate)
                .ToListAsync(cancellationToken);

            foreach (var customer in customers)
            {
                var entries = ledgerEntries.Where(l => l.CustomerId == customer.Id).OrderByDescending(l => l.TransactionDate).ToList();
                if (!entries.Any()) continue;

                decimal balance = entries.First().RunningBalance;
                if (balance <= 0) continue;

                var lastSettlement = entries.FirstOrDefault(e => e.Credit > 0);
                DateTime referenceDate = lastSettlement?.TransactionDate ?? entries.Last().TransactionDate;
                int ageDays = (request.AsOfDate - referenceDate).Days;

                var row = new CustomerAgingRow
                {
                    CustomerId = customer.Id,
                    Code = customer.Code,
                    NameAr = customer.NameAr,
                    CategoryName = customer.Category?.NameAr,
                    Total = balance
                };

                if (ageDays <= 30) row.Current = balance;
                else if (ageDays <= 60) row.Days30 = balance;
                else if (ageDays <= 90) row.Days60 = balance;
                else if (ageDays <= 120) row.Days90 = balance;
                else row.Over120 = balance;

                rows.Add(row);
            }
        }

        return new CustomerAgingResult
        {
            Mode = request.Mode,
            AsOfDate = request.AsOfDate,
            Rows = rows.OrderBy(r => r.Code).ToList()
        };
    }
}
