using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vendors;

public class GetVendorTrialBalanceQuery : IRequest<List<VendorTrialBalanceRow>>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public int? CategoryId { get; set; }
    public string? UserId { get; set; }
}

public class VendorTrialBalanceRow
{
    public int VendorId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    // رصيد افتتاحي
    public decimal OpeningDebit { get; set; }
    public decimal OpeningCredit { get; set; }
    // حركة الفترة
    public decimal PeriodDebit { get; set; }
    public decimal PeriodCredit { get; set; }
    // رصيد ختامي (من منظور الحسابات: طبيعته دائن للالتزامات)
    // لكن في ميزان المراجعة، نعرض رصيد ختامي مدين/دائن بشكل منفصل
    public decimal ClosingDebit => Math.Max(0, OpeningDebit - OpeningCredit + PeriodDebit - PeriodCredit);
    public decimal ClosingCredit => Math.Max(0, OpeningCredit - OpeningDebit + PeriodCredit - PeriodDebit);
}

public class GetVendorTrialBalanceQueryHandler : IRequestHandler<GetVendorTrialBalanceQuery, List<VendorTrialBalanceRow>>
{
    private readonly IERPDbContext _context;
    public GetVendorTrialBalanceQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<VendorTrialBalanceRow>> Handle(GetVendorTrialBalanceQuery request, CancellationToken cancellationToken)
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

        // Opening lines (before fromDate) grouped by VendorId
        var openingLinesQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.VendorId != null && vendorIds.Contains(l.VendorId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < request.FromDate);

        if (request.CostCenterId.HasValue)
            openingLinesQuery = openingLinesQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var openingLines = await openingLinesQuery
            .GroupBy(l => l.VendorId!.Value)
            .Select(g => new { VendorId = g.Key, Debit = g.Sum(l => l.DebitAmount), Credit = g.Sum(l => l.CreditAmount) })
            .ToListAsync(cancellationToken);

        // Period lines (fromDate to toDate) grouped by VendorId
        var periodLinesQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.VendorId != null && vendorIds.Contains(l.VendorId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= request.FromDate
                     && l.JournalEntry.EntryDate <= request.ToDate);

        if (request.CostCenterId.HasValue)
            periodLinesQuery = periodLinesQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var periodLines = await periodLinesQuery
            .GroupBy(l => l.VendorId!.Value)
            .Select(g => new { VendorId = g.Key, Debit = g.Sum(l => l.DebitAmount), Credit = g.Sum(l => l.CreditAmount) })
            .ToListAsync(cancellationToken);

        var openingDict = openingLines.ToDictionary(x => x.VendorId, x => x);
        var periodDict = periodLines.ToDictionary(x => x.VendorId, x => x);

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

        var result = vendors
            .Select(v =>
            {
                var ob = openingDict.TryGetValue(v.Id, out var o) ? o : null;
                var pb = periodDict.TryGetValue(v.Id, out var p) ? p : null;
                
                decimal openDebit = ob?.Debit ?? 0m;
                decimal openCredit = ob?.Credit ?? 0m;

                // Check if vendor account is dedicated
                bool isShared = false;
                if (v.AccountId.HasValue)
                {
                    isShared = (v.AccountId.Value == defaultVendorAccountId) || 
                               (accountUsageCount.TryGetValue(v.AccountId.Value, out var count) && count > 1);
                }

                if (!isShared && v.Account != null)
                {
                    decimal initBalance = v.Account.OpeningBalance;
                    if (v.Account.AccountNature == AccountNature.Credit)
                    {
                        if (initBalance >= 0)
                            openCredit += initBalance;
                        else
                            openDebit += Math.Abs(initBalance);
                    }
                    else
                    {
                        if (initBalance >= 0)
                            openDebit += initBalance;
                        else
                            openCredit += Math.Abs(initBalance);
                    }
                }

                return new VendorTrialBalanceRow
                {
                    VendorId = v.Id,
                    Code = v.Code,
                    NameAr = v.NameAr,
                    CategoryName = v.Category?.NameAr,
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
