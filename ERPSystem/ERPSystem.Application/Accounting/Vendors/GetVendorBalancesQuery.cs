using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vendors;

public class GetVendorBalancesQuery : IRequest<List<VendorBalanceDto>>
{
    public int? CategoryId { get; set; }
    public int? CostCenterId { get; set; }
    public bool OnlyWithBalance { get; set; } = false;
    public string? UserId { get; set; }
}

public class VendorBalanceDto
{
    public int VendorId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public int? AccountId { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    // الرصيد = إجمالي دائن - إجمالي مدين (موجب = دائن, سالب = مدين)
    public decimal Balance => TotalCredit - TotalDebit;
    public bool IsCredit => Balance >= 0;
}

public class GetVendorBalancesQueryHandler : IRequestHandler<GetVendorBalancesQuery, List<VendorBalanceDto>>
{
    private readonly IERPDbContext _context;
    public GetVendorBalancesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<VendorBalanceDto>> Handle(GetVendorBalancesQuery request, CancellationToken cancellationToken)
    {
        var vendorsQuery = _context.Vendors
            .Include(v => v.Category)
            .Include(v => v.Account)
            .Where(v => v.IsActive);

        if (request.CategoryId.HasValue)
            vendorsQuery = vendorsQuery.Where(v => v.CategoryId == request.CategoryId);

        if (!string.IsNullOrEmpty(request.UserId))
            vendorsQuery = vendorsQuery.Where(v => v.CategoryId != null &&
                _context.UserVendorCategories.Any(uv => uv.VendorCategoryId == v.CategoryId && uv.UserId == request.UserId));

        var vendors = await vendorsQuery.ToListAsync(cancellationToken);
        var vendorIds = vendors.Select(v => v.Id).ToList();

        // Get all posted journal lines for these vendors (sub-ledger)
        var linesQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.VendorId != null && vendorIds.Contains(l.VendorId.Value) && l.JournalEntry.Status == JournalEntryStatus.Posted);

        if (request.CostCenterId.HasValue)
            linesQuery = linesQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var lines = await linesQuery
            .GroupBy(l => l.VendorId!.Value)
            .Select(g => new { VendorId = g.Key, Debit = g.Sum(l => l.DebitAmount), Credit = g.Sum(l => l.CreditAmount) })
            .ToListAsync(cancellationToken);

        var lineDict = lines.ToDictionary(x => x.VendorId, x => x);

        // Get shared accounts check
        var defaultVendorAccountSetting = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == "DefaultVendorAccountId", cancellationToken);
        int? defaultVendorAccountId = null;
        if (defaultVendorAccountSetting != null && int.TryParse(defaultVendorAccountSetting.Value, out var defId))
        {
            defaultVendorAccountId = defId;
        }

        var accountUsageCount = vendors
            .Where(v => v.AccountId.HasValue)
            .GroupBy(v => v.AccountId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var result = vendors.Select(v =>
        {
            var vendorData = lineDict.ContainsKey(v.Id) ? lineDict[v.Id] : null;
            decimal debit = vendorData?.Debit ?? 0m;
            decimal credit = vendorData?.Credit ?? 0m;

            // Check if vendor account is dedicated
            bool isShared = false;
            if (v.AccountId.HasValue)
            {
                isShared = (v.AccountId.Value == defaultVendorAccountId) || 
                           (accountUsageCount.TryGetValue(v.AccountId.Value, out var count) && count > 1);
            }

            if (!isShared && v.Account != null)
            {
                decimal openingBalance = v.Account.OpeningBalance;
                if (v.Account.AccountNature == AccountNature.Credit)
                {
                    if (openingBalance >= 0)
                        credit += openingBalance;
                    else
                        debit += Math.Abs(openingBalance);
                }
                else
                {
                    if (openingBalance >= 0)
                        debit += openingBalance;
                    else
                        credit += Math.Abs(openingBalance);
                }
            }

            return new VendorBalanceDto
            {
                VendorId = v.Id,
                Code = v.Code,
                NameAr = v.NameAr,
                CategoryName = v.Category?.NameAr,
                AccountId = v.AccountId,
                TotalDebit = debit,
                TotalCredit = credit
            };
        }).ToList();

        if (request.OnlyWithBalance)
            result = result.Where(r => r.Balance != 0).ToList();

        return result.OrderBy(r => r.Code).ToList();
    }
}
