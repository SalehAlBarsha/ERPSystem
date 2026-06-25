using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vendors;

public class GetVendorStatementQuery : IRequest<VendorStatementResult>
{
    public int VendorId { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public string? CurrentUserId { get; set; }
}

public class VendorStatementLine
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

public class VendorStatementResult
{
    public int VendorId { get; set; }
    public string VendorCode { get; set; } = string.Empty;
    public string VendorNameAr { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? CategoryName { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public decimal ClosingBalance { get; set; }
    public List<VendorStatementLine> Lines { get; set; } = new();
}

public class GetVendorStatementQueryHandler : IRequestHandler<GetVendorStatementQuery, VendorStatementResult>
{
    private readonly IERPDbContext _context;
    public GetVendorStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<VendorStatementResult> Handle(GetVendorStatementQuery request, CancellationToken cancellationToken)
    {
        var vendor = await _context.Vendors
            .Include(v => v.Category)
            .Include(v => v.Account)
            .FirstOrDefaultAsync(v => v.Id == request.VendorId, cancellationToken);

        if (vendor == null) throw new Exception("المورد غير موجود.");

        // Opening balance for Vendor: Credit - Debit (liability) for this vendor
        var openingQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.VendorId == request.VendorId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < request.FromDate);

        if (request.CostCenterId.HasValue)
            openingQuery = openingQuery.Where(l => l.CostCenterId == request.CostCenterId);

        var openingLines = await openingQuery.ToListAsync(cancellationToken);
        decimal openingBalance = openingLines.Sum(l => l.CreditAmount - l.DebitAmount);
        
        // Add account's own opening balance if it's dedicated (not shared and not default)
        if (vendor.AccountId.HasValue)
        {
            var defaultVendorAccountSetting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "DefaultVendorAccountId", cancellationToken);
            int? defaultVendorAccountId = null;
            if (defaultVendorAccountSetting != null && int.TryParse(defaultVendorAccountSetting.Value, out var defId))
            {
                defaultVendorAccountId = defId;
            }

            bool isShared = (vendor.AccountId.Value == defaultVendorAccountId) || 
                            await _context.Vendors.AnyAsync(v => v.Id != vendor.Id && v.AccountId == vendor.AccountId.Value, cancellationToken);

            if (!isShared && vendor.Account != null)
            {
                var acc = vendor.Account;
                if (acc.AccountNature == AccountNature.Credit)
                    openingBalance += acc.OpeningBalance;
                else
                    openingBalance -= acc.OpeningBalance;
            }
        }

        // Period lines for this vendor
        var periodQuery = _context.JournalEntryLines
            .Include(l => l.JournalEntry)
                .ThenInclude(j => j.Currency)
            .Include(l => l.CostCenter)
            .Where(l => l.VendorId == request.VendorId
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
        var lines = new List<VendorStatementLine>();
        foreach (var line in periodLines)
        {
            running += line.CreditAmount - line.DebitAmount;
            int eid = line.JournalEntry.Id;
            string source = voucherLookup.TryGetValue(eid, out var v)
                ? $"{(v.VoucherType == VoucherType.Receipt ? "سند قبض" : "سند صرف")} ({v.VoucherNumber})"
                : $"قيد يومية ({line.JournalEntry.EntryNumber})";

            lines.Add(new VendorStatementLine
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

        return new VendorStatementResult
        {
            VendorId = vendor.Id,
            VendorCode = vendor.Code,
            VendorNameAr = vendor.NameAr,
            Phone = vendor.Phone,
            CategoryName = vendor.Category?.NameAr,
            OpeningBalance = openingBalance,
            TotalDebit = periodLines.Sum(l => l.DebitAmount),
            TotalCredit = periodLines.Sum(l => l.CreditAmount),
            ClosingBalance = running,
            Lines = lines
        };
    }
}
