using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Services;

public class RecalculatePartyBalancesResult
{
    public int CustomersUpdated { get; set; }
    public int VendorsUpdated { get; set; }
}

public class RecalculatePartyBalancesCommand : IRequest<RecalculatePartyBalancesResult>
{
}

public class RecalculatePartyBalancesCommandHandler : IRequestHandler<RecalculatePartyBalancesCommand, RecalculatePartyBalancesResult>
{
    private readonly IERPDbContext _context;
    public RecalculatePartyBalancesCommandHandler(IERPDbContext context) => _context = context;

    public async Task<RecalculatePartyBalancesResult> Handle(RecalculatePartyBalancesCommand request, CancellationToken cancellationToken)
    {
        var customers = await _context.Customers
            .Include(c => c.Account)
            .ToListAsync(cancellationToken);

        var customerOpening = await PartySubledgerHelper.GetDedicatedCustomerOpeningBalancesAsync(
            _context, customers, DateTime.Today, null, cancellationToken);

        var customerPosted = await _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.CustomerId.HasValue && l.JournalEntry.Status == JournalEntryStatus.Posted)
            .GroupBy(l => l.CustomerId!.Value)
            .Select(g => new
            {
                CustomerId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.CustomerId, cancellationToken);

        int customersUpdated = 0;
        foreach (var c in customers)
        {
            var ob = customerOpening.TryGetValue(c.Id, out var o) ? o : (0m, 0m);
            var tx = customerPosted.TryGetValue(c.Id, out var t) ? (t.Debit, t.Credit) : (0m, 0m);
            decimal newBal = (ob.Item1 + tx.Item1) - (ob.Item2 + tx.Item2);
            if (c.Balance != newBal)
            {
                c.Balance = newBal;
                c.UpdatedAt = DateTime.UtcNow;
                customersUpdated++;
            }
        }

        var vendors = await _context.Vendors
            .Include(v => v.Account)
            .ToListAsync(cancellationToken);

        var vendorOpening = await PartySubledgerHelper.GetDedicatedVendorOpeningBalancesAsync(
            _context, vendors, DateTime.Today, null, cancellationToken);

        var vendorPosted = await _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.VendorId.HasValue && l.JournalEntry.Status == JournalEntryStatus.Posted)
            .GroupBy(l => l.VendorId!.Value)
            .Select(g => new
            {
                VendorId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.VendorId, cancellationToken);

        int vendorsUpdated = 0;
        foreach (var v in vendors)
        {
            var ob = vendorOpening.TryGetValue(v.Id, out var o) ? o : (0m, 0m);
            var tx = vendorPosted.TryGetValue(v.Id, out var t) ? (t.Debit, t.Credit) : (0m, 0m);
            decimal newBal = (ob.Item2 + tx.Item2) - (ob.Item1 + tx.Item1);
            if (v.Balance != newBal)
            {
                v.Balance = newBal;
                v.UpdatedAt = DateTime.UtcNow;
                vendorsUpdated++;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return new RecalculatePartyBalancesResult
        {
            CustomersUpdated = customersUpdated,
            VendorsUpdated = vendorsUpdated
        };
    }
}
