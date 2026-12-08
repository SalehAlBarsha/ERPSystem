using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vendors;

public enum VendorAgingMode { Order, Balance }

public class GetVendorAgingQuery : IRequest<VendorAgingResult>
{
    public DateTime AsOfDate { get; set; } = DateTime.Today;
    public VendorAgingMode Mode { get; set; } = VendorAgingMode.Order;
    public int? CategoryId { get; set; }
    public string? UserId { get; set; }
}

public class VendorAgingRow
{
    public int VendorId { get; set; }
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

public class VendorAgingResult
{
    public VendorAgingMode Mode { get; set; }
    public DateTime AsOfDate { get; set; }
    public List<VendorAgingRow> Rows { get; set; } = new();
    public decimal TotalAll => Rows.Sum(r => r.Total);
    public decimal TotalCurrent => Rows.Sum(r => r.Current);
    public decimal TotalDays30 => Rows.Sum(r => r.Days30);
    public decimal TotalDays60 => Rows.Sum(r => r.Days60);
    public decimal TotalDays90 => Rows.Sum(r => r.Days90);
    public decimal TotalOver120 => Rows.Sum(r => r.Over120);
}

public class GetVendorAgingQueryHandler : IRequestHandler<GetVendorAgingQuery, VendorAgingResult>
{
    private readonly IERPDbContext _context;
    public GetVendorAgingQueryHandler(IERPDbContext context) => _context = context;

    public async Task<VendorAgingResult> Handle(GetVendorAgingQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate.Date;
        var asOfExclusive = AccountingTreeHelper.EndOfDayExclusive(asOfDate);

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
        var rows = new List<VendorAgingRow>();

        if (!vendorIds.Any())
        {
            return new VendorAgingResult { Mode = request.Mode, AsOfDate = asOfDate, Rows = rows };
        }

        var openingMap = await PartySubledgerHelper.GetDedicatedVendorOpeningBalancesAsync(
            _context, vendors, asOfDate, null, cancellationToken);

        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, asOfDate, cancellationToken);

        var postedLinesQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Include(l => l.JournalEntry)
            .Where(l => l.VendorId.HasValue && vendorIds.Contains(l.VendorId.Value)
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
                VendorId = l.VendorId!.Value,
                Date = l.JournalEntry.EntryDate,
                Debit = l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount,
                Credit = l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount
            })
            .ToListAsync(cancellationToken);

        var linesByVendor = postedLines.GroupBy(l => l.VendorId).ToDictionary(g => g.Key, g => g.ToList());

        if (request.Mode == VendorAgingMode.Order)
        {
            var purchaseInvoices = await _context.PurchaseInvoices
                .AsNoTracking()
                .Where(pi => vendorIds.Contains(pi.VendorId)
                          && pi.Status == PurchaseInvoiceStatus.Posted
                          && pi.InvoiceType != PurchaseInvoiceType.Return
                          && pi.InvoiceDate < asOfExclusive)
                .OrderBy(pi => pi.InvoiceDate)
                .ToListAsync(cancellationToken);

            var orders = await _context.PurchaseOrders
                .AsNoTracking()
                .Where(po => vendorIds.Contains(po.VendorId)
                          && po.Status != PurchaseOrderStatus.Canceled
                          && po.Status != PurchaseOrderStatus.Draft
                          && po.OrderDate < asOfExclusive)
                .OrderByDescending(po => po.OrderDate)
                .ToListAsync(cancellationToken);

            foreach (var vendor in vendors)
            {
                var vendorInvoices = purchaseInvoices.Where(pi => pi.VendorId == vendor.Id && pi.RemainingAmount > 0).ToList();
                var row = new VendorAgingRow
                {
                    VendorId = vendor.Id,
                    Code = vendor.Code,
                    NameAr = vendor.NameAr,
                    CategoryName = vendor.Category?.NameAr
                };

                if (vendorInvoices.Any())
                {
                    foreach (var inv in vendorInvoices)
                    {
                        int ageDays = Math.Max(0, (asOfDate - inv.InvoiceDate.Date).Days);
                        AddToBucket(row, ageDays, inv.RemainingAmount);
                    }
                    row.Total = row.Current + row.Days30 + row.Days60 + row.Days90 + row.Over120;
                    if (row.Total > 0) rows.Add(row);
                    continue;
                }

                decimal netBalance = 0m;
                if (openingMap.TryGetValue(vendor.Id, out var ob))
                    netBalance += ob.Credit - ob.Debit;
                if (linesByVendor.TryGetValue(vendor.Id, out var vLines))
                    netBalance += vLines.Sum(l => l.Credit - l.Debit);

                if (netBalance <= 0) continue;

                var vendorOrders = orders.Where(po => po.VendorId == vendor.Id).ToList();

                decimal remaining = netBalance;
                foreach (var po in vendorOrders)
                {
                    if (remaining <= 0) break;
                    decimal poAmount = po.TotalAmount + po.TaxAmount;
                    if (poAmount <= 0) continue;

                    decimal allocated = Math.Min(remaining, poAmount);
                    int ageDays = Math.Max(0, (asOfDate - po.OrderDate.Date).Days);
                    AddToBucket(row, ageDays, allocated);
                    remaining -= allocated;
                }

                if (remaining > 0)
                {
                    row.Over120 += remaining;
                }

                row.Total = row.Current + row.Days30 + row.Days60 + row.Days90 + row.Over120;
                if (row.Total > 0) rows.Add(row);
            }
        }
        else
        {
            // FIFO Balance-Based aging by l.VendorId (fixes former l.AccountId grouping bug)
            foreach (var vendor in vendors)
            {
                var credits = new List<(DateTime Date, decimal Amount)>();
                decimal totalDebits = 0m;

                if (openingMap.TryGetValue(vendor.Id, out var ob))
                {
                    decimal netOb = ob.Credit - ob.Debit;
                    if (netOb > 0) credits.Add((DateTime.MinValue, netOb));
                    else if (netOb < 0) totalDebits += Math.Abs(netOb);
                }

                if (linesByVendor.TryGetValue(vendor.Id, out var vLines))
                {
                    foreach (var l in vLines)
                    {
                        if (l.Credit > 0) credits.Add((l.Date.Date, l.Credit));
                        if (l.Debit > 0) totalDebits += l.Debit;
                    }
                }

                var row = new VendorAgingRow
                {
                    VendorId = vendor.Id,
                    Code = vendor.Code,
                    NameAr = vendor.NameAr,
                    CategoryName = vendor.Category?.NameAr
                };

                // Consume payments (Debits) against oldest payables (Credits) first (FIFO)
                foreach (var c in credits)
                {
                    if (totalDebits >= c.Amount)
                    {
                        totalDebits -= c.Amount;
                        continue;
                    }

                    decimal unpaid = c.Amount - totalDebits;
                    totalDebits = 0m;

                    int ageDays = c.Date == DateTime.MinValue ? 999 : Math.Max(0, (asOfDate - c.Date).Days);
                    AddToBucket(row, ageDays, unpaid);
                }

                row.Total = row.Current + row.Days30 + row.Days60 + row.Days90 + row.Over120;
                if (row.Total > 0) rows.Add(row);
            }
        }

        return new VendorAgingResult
        {
            Mode = request.Mode,
            AsOfDate = asOfDate,
            Rows = rows.OrderBy(r => r.Code).ToList()
        };
    }

    private static void AddToBucket(VendorAgingRow row, int ageDays, decimal amount)
    {
        if (ageDays <= 30) row.Current += amount;
        else if (ageDays <= 60) row.Days30 += amount;
        else if (ageDays <= 90) row.Days60 += amount;
        else if (ageDays <= 120) row.Days90 += amount;
        else row.Over120 += amount;
    }
}
