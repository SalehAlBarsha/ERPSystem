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
    // رصيد افتتاحي
    public decimal OpeningDebit { get; set; }
    public decimal OpeningCredit { get; set; }
    // حركة الفترة
    public decimal PeriodDebit { get; set; }
    public decimal PeriodCredit { get; set; }
    // رصيد ختامي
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
            .Include(c => c.Category)
            .Include(c => c.Account)
            .Where(c => c.IsActive);

        if (request.CategoryId.HasValue)
            customersQuery = customersQuery.Where(c => c.CategoryId == request.CategoryId);

        if (!string.IsNullOrEmpty(request.UserId))
            customersQuery = customersQuery.Where(c => c.CategoryId != null &&
                _context.UserCustomerCategories.Any(uc => uc.CustomerCategoryId == c.CategoryId && uc.UserId == request.UserId));

        var customers = await customersQuery.ToListAsync(cancellationToken);
        var customerIds = customers.Select(c => c.Id).ToList();

        // Opening lines (before fromDate) grouped by CustomerId
        var openingLinesQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.CustomerId != null && customerIds.Contains(l.CustomerId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < request.FromDate);

        if (request.CostCenterId.HasValue)
            openingLinesQuery = openingLinesQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var openingLines = await openingLinesQuery
            .GroupBy(l => l.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Debit = g.Sum(l => l.DebitAmount), Credit = g.Sum(l => l.CreditAmount) })
            .ToListAsync(cancellationToken);

        // Period lines (fromDate to toDate) grouped by CustomerId
        var periodLinesQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.CustomerId != null && customerIds.Contains(l.CustomerId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= request.FromDate
                     && l.JournalEntry.EntryDate <= request.ToDate);

        if (request.CostCenterId.HasValue)
            periodLinesQuery = periodLinesQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var periodLines = await periodLinesQuery
            .GroupBy(l => l.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Debit = g.Sum(l => l.DebitAmount), Credit = g.Sum(l => l.CreditAmount) })
            .ToListAsync(cancellationToken);

        var openingDict = openingLines.ToDictionary(x => x.CustomerId, x => x);
        var periodDict = periodLines.ToDictionary(x => x.CustomerId, x => x);

        // Get shared accounts check
        var defaultCustomerAccountSetting = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == "DefaultCustomerAccountId", cancellationToken);
        int? defaultCustomerAccountId = null;
        if (defaultCustomerAccountSetting != null && int.TryParse(defaultCustomerAccountSetting.Value, out var defId))
        {
            defaultCustomerAccountId = defId;
        }

        var accountUsageCount = customers
            .Where(c => c.AccountId.HasValue)
            .GroupBy(c => c.AccountId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var result = customers
            .Select(c =>
            {
                var ob = openingDict.TryGetValue(c.Id, out var o) ? o : null;
                var pb = periodDict.TryGetValue(c.Id, out var p) ? p : null;
                
                decimal openDebit = ob?.Debit ?? 0m;
                decimal openCredit = ob?.Credit ?? 0m;

                // Check if customer account is dedicated
                bool isShared = false;
                if (c.AccountId.HasValue)
                {
                    isShared = (c.AccountId.Value == defaultCustomerAccountId) || 
                               (accountUsageCount.TryGetValue(c.AccountId.Value, out var count) && count > 1);
                }

                if (!isShared && c.Account != null)
                {
                    decimal initBalance = c.Account.OpeningBalance;
                    openDebit += initBalance > 0 ? initBalance : 0;
                    openCredit += initBalance < 0 ? -initBalance : 0;
                }

                return new CustomerTrialBalanceRow
                {
                    CustomerId = c.Id,
                    Code = c.Code,
                    NameAr = c.NameAr,
                    CategoryName = c.Category?.NameAr,
                    OpeningDebit = openDebit,
                    OpeningCredit = openCredit,
                    PeriodDebit = pb?.Debit ?? 0m,
                    PeriodCredit = pb?.Credit ?? 0m
                };
            })
            .Where(r => r.OpeningDebit != 0 || r.OpeningCredit != 0 || r.PeriodDebit != 0 || r.PeriodCredit != 0)
            .OrderBy(r => r.Code)
            .ToList();

        return result;
    }
}
