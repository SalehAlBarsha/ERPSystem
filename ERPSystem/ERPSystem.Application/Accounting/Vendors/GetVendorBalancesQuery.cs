using ERPSystem.Application.Accounting.Services;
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
            .AsNoTracking()
            .Include(v => v.Category)
            .Include(v => v.Account)
            .AsQueryable();

        if (request.CategoryId.HasValue)
            vendorsQuery = vendorsQuery.Where(v => v.CategoryId == request.CategoryId);

        vendorsQuery = PartySubledgerHelper.ApplyVendorRls(vendorsQuery, _context, request.UserId);

        var vendors = await vendorsQuery.ToListAsync(cancellationToken);
        var vendorIds = vendors.Select(v => v.Id).ToList();

        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, DateTime.Today, cancellationToken);

        var linesQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.VendorId != null && vendorIds.Contains(l.VendorId.Value)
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
            .GroupBy(l => l.VendorId!.Value)
            .Select(g => new
            {
                VendorId = g.Key,
                Debit = g.Sum(l => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount),
                Credit = g.Sum(l => l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount)
            })
            .ToDictionaryAsync(x => x.VendorId, cancellationToken);

        var openingMap = await PartySubledgerHelper.GetDedicatedVendorOpeningBalancesAsync(
            _context, vendors, DateTime.Today, request.CostCenterId, cancellationToken);

        var result = vendors.Select(v =>
        {
            var vendorData = lineDict.TryGetValue(v.Id, out var ld) ? ld : null;
            decimal debit = vendorData?.Debit ?? 0m;
            decimal credit = vendorData?.Credit ?? 0m;

            if (openingMap.TryGetValue(v.Id, out var ob))
            {
                debit += ob.Debit;
                credit += ob.Credit;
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
        })
        .Where(dto =>
        {
            var vend = vendors.First(v => v.Id == dto.VendorId);
            if (!vend.IsActive && dto.Balance == 0) return false;
            return !request.OnlyWithBalance || dto.Balance != 0;
        })
        .OrderBy(r => r.Code)
        .ToList();

        return result;
    }
}
