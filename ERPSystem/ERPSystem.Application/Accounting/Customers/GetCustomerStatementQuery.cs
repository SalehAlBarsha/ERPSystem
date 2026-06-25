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
            .Include(c => c.Category)
            .Include(c => c.Account)
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);

        if (customer == null) throw new Exception("العميل غير موجود.");

        // Opening balance: sum of all posted journal lines before fromDate for this customer
        var openingQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.CustomerId == request.CustomerId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < request.FromDate);

        if (request.CostCenterId.HasValue)
            openingQuery = openingQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var openingLines = await openingQuery.ToListAsync(cancellationToken);
        decimal openingBalance = openingLines.Sum(l => l.DebitAmount - l.CreditAmount);

        // Add account's own opening balance if it's dedicated (not shared and not default)
        if (customer.AccountId.HasValue)
        {
            var defaultCustomerAccountSetting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "DefaultCustomerAccountId", cancellationToken);
            int? defaultCustomerAccountId = null;
            if (defaultCustomerAccountSetting != null && int.TryParse(defaultCustomerAccountSetting.Value, out var defId))
            {
                defaultCustomerAccountId = defId;
            }

            bool isShared = (customer.AccountId.Value == defaultCustomerAccountId) || 
                            await _context.Customers.AnyAsync(c => c.Id != customer.Id && c.AccountId == customer.AccountId.Value, cancellationToken);

            if (!isShared && customer.Account != null)
            {
                openingBalance += customer.Account.OpeningBalance;
            }
        }

        // Period lines for this customer
        var periodQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
                .ThenInclude(j => j.Currency)
            .Include(l => l.CostCenter)
            .Where(l => l.CustomerId == request.CustomerId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= request.FromDate
                     && l.JournalEntry.EntryDate <= request.ToDate);

        if (request.CostCenterId.HasValue)
            periodQuery = periodQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var periodLines = await periodQuery
            .OrderBy(l => l.JournalEntry.EntryDate)
            .ThenBy(l => l.JournalEntry.EntryNumber)
            .ToListAsync(cancellationToken);

        // Map sources (vouchers)
        var entryIds = periodLines.Select(l => l.JournalEntry.Id).Distinct().ToList();
        var vouchers = await _context.Vouchers
            .Where(v => v.JournalEntryId.HasValue && entryIds.Contains(v.JournalEntryId.Value))
            .ToListAsync(cancellationToken);
        var voucherLookup = vouchers.GroupBy(v => v.JournalEntryId!.Value).ToDictionary(g => g.Key, g => g.First());

        decimal running = openingBalance;
        var lines = new List<CustomerStatementLine>();
        foreach (var line in periodLines)
        {
            running += line.DebitAmount - line.CreditAmount;
            int eid = line.JournalEntry.Id;
            string source = voucherLookup.TryGetValue(eid, out var v)
                ? $"{(v.VoucherType == VoucherType.Receipt ? "سند قبض" : "سند صرف")} ({v.VoucherNumber})"
                : $"قيد يومية ({line.JournalEntry.EntryNumber})";

            lines.Add(new CustomerStatementLine
            {
                Date = line.JournalEntry.EntryDate,
                DocumentNumber = line.JournalEntry.EntryNumber,
                Description = line.Description ?? line.JournalEntry.Description,
                Debit = line.DebitAmount,
                Credit = line.CreditAmount,
                RunningBalance = running,
                CostCenterName = line.CostCenter?.NameAr,
                Source = source,
                EntryId = eid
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
            TotalDebit = periodLines.Sum(l => l.DebitAmount),
            TotalCredit = periodLines.Sum(l => l.CreditAmount),
            ClosingBalance = running,
            Lines = lines
        };
    }
}
