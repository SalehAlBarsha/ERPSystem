using ERPSystem.Application.Accounting.Services;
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
            .AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Account)
            .AsQueryable();

        if (request.CategoryId.HasValue)
            customersQuery = customersQuery.Where(c => c.CategoryId == request.CategoryId);

        customersQuery = PartySubledgerHelper.ApplyCustomerRls(customersQuery, _context, request.UserId);

        var customers = await customersQuery.ToListAsync(cancellationToken);
        var customerIds = customers.Select(c => c.Id).ToList();

        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, DateTime.Today, cancellationToken);

        var linesQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.CustomerId != null && customerIds.Contains(l.CustomerId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted);

        if (excludedOpeningJeIds.Any())
            linesQuery = linesQuery.Where(l => !excludedOpeningJeIds.Contains(l.JournalEntryId));
        if (baselineStart.HasValue)
            linesQuery = linesQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        if (request.CostCenterId.HasValue)
        {
            var ccIds = await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken);
            linesQuery = linesQuery.Where(l => l.CostCenterId.HasValue && ccIds.Contains(l.CostCenterId.Value));
        }

        var lineDict = await linesQuery
            .GroupBy(l => l.CustomerId!.Value)
            .Select(g => new
            {
                CustomerId = g.Key,
                Debit = g.Sum(l => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount),
                Credit = g.Sum(l => l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount)
            })
            .ToDictionaryAsync(x => x.CustomerId, cancellationToken);

        var openingMap = await PartySubledgerHelper.GetDedicatedCustomerOpeningBalancesAsync(
            _context, customers, DateTime.Today, request.CostCenterId, cancellationToken);

        var result = customers.Select(c =>
        {
            var customerData = lineDict.TryGetValue(c.Id, out var ld) ? ld : null;
            decimal debit = customerData?.Debit ?? 0m;
            decimal credit = customerData?.Credit ?? 0m;

            if (openingMap.TryGetValue(c.Id, out var ob))
            {
                debit += ob.Debit;
                credit += ob.Credit;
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
        })
        .Where(dto =>
        {
            var cust = customers.First(c => c.Id == dto.CustomerId);
            if (!cust.IsActive && dto.Balance == 0) return false;
            return !request.OnlyWithBalance || dto.Balance != 0;
        })
        .OrderBy(r => r.Code)
        .ToList();

        return result;
    }
}
