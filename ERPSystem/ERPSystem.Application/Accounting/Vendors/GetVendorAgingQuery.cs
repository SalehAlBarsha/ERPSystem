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
        var rows = new List<VendorAgingRow>();

        if (request.Mode == VendorAgingMode.Order)
        {
            // System 1: Order-based aging from Purchase Orders
            var vendorIds = vendors.Select(v => v.Id).ToList();
            var orders = await _context.PurchaseOrders
                .Where(o => vendorIds.Contains(o.VendorId)
                         && o.Status != PurchaseOrderStatus.Canceled
                         && o.OrderDate <= request.AsOfDate)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync(cancellationToken);

            foreach (var vendor in vendors)
            {
                var vendorOrders = orders.Where(o => o.VendorId == vendor.Id).ToList();
                decimal remainingBalance = vendor.Balance;

                var row = new VendorAgingRow
                {
                    VendorId = vendor.Id,
                    Code = vendor.Code,
                    NameAr = vendor.NameAr,
                    CategoryName = vendor.Category?.NameAr,
                    Total = remainingBalance
                };

                if (remainingBalance <= 0) continue;

                foreach (var po in vendorOrders)
                {
                    if (remainingBalance <= 0) break;

                    decimal orderAmount = po.NetAmount;
                    decimal allocated = Math.Min(remainingBalance, orderAmount);
                    remainingBalance -= allocated;

                    int ageDays = (request.AsOfDate - po.OrderDate).Days;
                    if (ageDays <= 30) row.Current += allocated;
                    else if (ageDays <= 60) row.Days30 += allocated;
                    else if (ageDays <= 90) row.Days60 += allocated;
                    else if (ageDays <= 120) row.Days90 += allocated;
                    else row.Over120 += allocated;
                }

                if (remainingBalance > 0)
                    row.Over120 += remainingBalance;

                rows.Add(row);
            }
        }
        else
        {
            // System 2: Balance-based aging from General Ledger (Journal Entry Lines)
            var accountIds = vendors.Where(v => v.AccountId.HasValue).Select(v => v.AccountId!.Value).Distinct().ToList();
            var allLines = await _context.JournalEntryLines
                .Include(l => l.JournalEntry)
                .Where(l => accountIds.Contains(l.AccountId)
                         && l.JournalEntry.Status == JournalEntryStatus.Posted
                         && l.JournalEntry.EntryDate <= request.AsOfDate)
                .ToListAsync(cancellationToken);

            foreach (var vendor in vendors)
            {
                if (!vendor.AccountId.HasValue) continue;
                int accountId = vendor.AccountId.Value;

                var vendorLines = allLines.Where(l => l.AccountId == accountId).ToList();
                
                // Calculate vendor balance: Credit - Debit (plus account opening balance if Credit nature)
                decimal openingBalance = vendor.Account?.OpeningBalance ?? 0m;
                decimal periodCredit = vendorLines.Sum(l => l.CreditAmount);
                decimal periodDebit = vendorLines.Sum(l => l.DebitAmount);

                decimal balance = periodCredit - periodDebit;
                if (vendor.Account != null)
                {
                    if (vendor.Account.AccountNature == AccountNature.Credit)
                        balance += openingBalance;
                    else
                        balance -= openingBalance;
                }

                if (balance <= 0) continue;

                var row = new VendorAgingRow
                {
                    VendorId = vendor.Id,
                    Code = vendor.Code,
                    NameAr = vendor.NameAr,
                    CategoryName = vendor.Category?.NameAr,
                    Total = balance
                };

                // Distribute balance over posted Journal Lines with CreditAmount > 0 (purchases/invoices) ordered desc
                var creditLines = vendorLines
                    .Where(l => l.CreditAmount > 0)
                    .OrderByDescending(l => l.JournalEntry.EntryDate)
                    .ToList();

                decimal remainingBalance = balance;
                foreach (var line in creditLines)
                {
                    if (remainingBalance <= 0) break;

                    decimal lineCredit = line.CreditAmount;
                    decimal allocated = Math.Min(remainingBalance, lineCredit);
                    remainingBalance -= allocated;

                    int ageDays = (request.AsOfDate - line.JournalEntry.EntryDate).Days;
                    if (ageDays <= 30) row.Current += allocated;
                    else if (ageDays <= 60) row.Days30 += allocated;
                    else if (ageDays <= 90) row.Days60 += allocated;
                    else if (ageDays <= 120) row.Days90 += allocated;
                    else row.Over120 += allocated;
                }

                if (remainingBalance > 0)
                    row.Over120 += remainingBalance;

                rows.Add(row);
            }
        }

        return new VendorAgingResult
        {
            Mode = request.Mode,
            AsOfDate = request.AsOfDate,
            Rows = rows.OrderBy(r => r.Code).ToList()
        };
    }
}
