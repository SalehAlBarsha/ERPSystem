using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Customers;

public class GetCustomerBalancesQuery : IRequest<List<CustomerBalanceDto>>
{
    public int? CategoryId { get; set; }
    public int? CostCenterId { get; set; }
    public bool OnlyWithBalance { get; set; } = false;
    public string? UserId { get; set; }
}

public class CustomerBalanceDto
{
    public int CustomerId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public int? AccountId { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    // الرصيد = إجمالي مدين - إجمالي دائن (موجب = مدين, سالب = دائن)
    public decimal Balance => TotalDebit - TotalCredit;
    public bool IsDebit => Balance >= 0;
}

public class GetCustomerBalancesQueryHandler : IRequestHandler<GetCustomerBalancesQuery, List<CustomerBalanceDto>>
{
    private readonly IERPDbContext _context;
    public GetCustomerBalancesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<CustomerBalanceDto>> Handle(GetCustomerBalancesQuery request, CancellationToken cancellationToken)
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

        // Get all posted journal lines for these customers (sub-ledger)
        var linesQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.CustomerId != null && customerIds.Contains(l.CustomerId.Value) && l.JournalEntry.Status == JournalEntryStatus.Posted);

        if (request.CostCenterId.HasValue)
            linesQuery = linesQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var lines = await linesQuery
            .GroupBy(l => l.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Debit = g.Sum(l => l.DebitAmount), Credit = g.Sum(l => l.CreditAmount) })
            .ToListAsync(cancellationToken);

        var lineDict = lines.ToDictionary(x => x.CustomerId, x => x);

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

        var result = customers.Select(c =>
        {
            var customerData = lineDict.ContainsKey(c.Id) ? lineDict[c.Id] : null;
            decimal debit = customerData?.Debit ?? 0m;
            decimal credit = customerData?.Credit ?? 0m;

            // Check if customer account is dedicated
            bool isShared = false;
            if (c.AccountId.HasValue)
            {
                isShared = (c.AccountId.Value == defaultCustomerAccountId) || 
                           (accountUsageCount.TryGetValue(c.AccountId.Value, out var count) && count > 1);
            }

            if (!isShared && c.Account != null)
            {
                decimal openingBalance = c.Account.OpeningBalance;
                debit += openingBalance > 0 ? openingBalance : 0;
                credit += openingBalance < 0 ? -openingBalance : 0;
            }

            return new CustomerBalanceDto
            {
                CustomerId = c.Id,
                Code = c.Code,
                NameAr = c.NameAr,
                CategoryName = c.Category?.NameAr,
                AccountId = c.AccountId,
                TotalDebit = debit,
                TotalCredit = credit
            };
        }).ToList();

        if (request.OnlyWithBalance)
            result = result.Where(r => r.Balance != 0).ToList();

        return result.OrderBy(r => r.Code).ToList();
    }
}
