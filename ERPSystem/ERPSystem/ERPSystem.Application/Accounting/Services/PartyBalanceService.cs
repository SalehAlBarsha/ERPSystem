using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Sales.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Services;

public static class PartyBalanceService
{
    /// <summary>
    /// Updates Customer.Balance / Vendor.Balance and writes CustomerLedger / VendorLedger entries
    /// when a JournalEntry is posted or reversed, if AccountingSettings.PartyBalanceSource == StoredLedger.
    /// </summary>
    public static async Task ApplyJournalEntryToPartiesAsync(
        IERPDbContext context,
        JournalEntry entry,
        bool isReversal,
        string transactionType = "JournalEntry",
        CancellationToken cancellationToken = default)
    {
        if (entry.Lines == null || !entry.Lines.Any()) return;

        var settings = await context.AccountingSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if ((settings?.PartyBalanceSource ?? PartyBalanceSource.StoredLedger) != PartyBalanceSource.StoredLedger)
            return;

        // Customer lines
        var customerIds = entry.Lines
            .Where(l => l.CustomerId.HasValue)
            .Select(l => l.CustomerId!.Value)
            .Distinct()
            .ToList();

        if (customerIds.Any())
        {
            var customers = await context.Customers
                .Where(c => customerIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, cancellationToken);

            HashSet<int> alreadyRecordedCustomers = new();
            if (!isReversal && entry.Id > 0)
            {
                var recordedIds = await context.CustomerLedgers
                    .AsNoTracking()
                    .Where(cl => customerIds.Contains(cl.CustomerId)
                              && ((cl.ReferenceId == entry.Id && cl.ReferenceNumber == entry.EntryNumber && cl.TransactionType == transactionType)
                                  || (!string.IsNullOrWhiteSpace(entry.Reference)
                                      && transactionType == "JournalEntry"
                                      && cl.ReferenceNumber == entry.Reference
                                      && cl.TransactionType != "JournalEntry"
                                      && cl.TransactionType != "JournalEntry-Edit"
                                      && cl.TransactionType != "JournalReversal")))
                    .Select(cl => cl.CustomerId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
                alreadyRecordedCustomers = recordedIds.ToHashSet();
            }

            foreach (var line in entry.Lines.Where(l => l.CustomerId.HasValue))
            {
                if (!customers.TryGetValue(line.CustomerId!.Value, out var customer)) continue;
                if (alreadyRecordedCustomers.Contains(customer.Id)) continue;

                decimal debit = isReversal
                    ? (line.BaseCreditAmount != 0 ? line.BaseCreditAmount : line.CreditAmount)
                    : (line.BaseDebitAmount != 0 ? line.BaseDebitAmount : line.DebitAmount);
                decimal credit = isReversal
                    ? (line.BaseDebitAmount != 0 ? line.BaseDebitAmount : line.DebitAmount)
                    : (line.BaseCreditAmount != 0 ? line.BaseCreditAmount : line.CreditAmount);

                // Customer is Debit-nature: Debit increases Balance, Credit decreases Balance
                customer.Balance += (debit - credit);
                customer.UpdatedAt = DateTime.UtcNow;

                context.CustomerLedgers.Add(new CustomerLedger
                {
                    CustomerId = customer.Id,
                    TransactionDate = entry.EntryDate,
                    TransactionType = isReversal ? $"{transactionType}-Reversal" : transactionType,
                    ReferenceNumber = entry.EntryNumber,
                    ReferenceId = entry.Id,
                    Debit = debit,
                    Credit = credit,
                    RunningBalance = customer.Balance,
                    Notes = string.IsNullOrWhiteSpace(line.Description) ? entry.Description : line.Description,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        // Vendor lines
        var vendorIds = entry.Lines
            .Where(l => l.VendorId.HasValue)
            .Select(l => l.VendorId!.Value)
            .Distinct()
            .ToList();

        if (vendorIds.Any())
        {
            var vendors = await context.Vendors
                .Where(v => vendorIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, cancellationToken);

            HashSet<int> alreadyRecordedVendors = new();
            if (!isReversal && entry.Id > 0)
            {
                var recordedIds = await context.VendorLedgers
                    .AsNoTracking()
                    .Where(vl => vendorIds.Contains(vl.VendorId)
                              && ((vl.ReferenceId == entry.Id && vl.ReferenceNumber == entry.EntryNumber && vl.TransactionType == transactionType)
                                  || (!string.IsNullOrWhiteSpace(entry.Reference)
                                      && transactionType == "JournalEntry"
                                      && vl.ReferenceNumber == entry.Reference
                                      && vl.TransactionType != "JournalEntry"
                                      && vl.TransactionType != "JournalEntry-Edit"
                                      && vl.TransactionType != "JournalReversal")))
                    .Select(vl => vl.VendorId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
                alreadyRecordedVendors = recordedIds.ToHashSet();
            }

            foreach (var line in entry.Lines.Where(l => l.VendorId.HasValue))
            {
                if (!vendors.TryGetValue(line.VendorId!.Value, out var vendor)) continue;
                if (alreadyRecordedVendors.Contains(vendor.Id)) continue;

                decimal debit = isReversal
                    ? (line.BaseCreditAmount != 0 ? line.BaseCreditAmount : line.CreditAmount)
                    : (line.BaseDebitAmount != 0 ? line.BaseDebitAmount : line.DebitAmount);
                decimal credit = isReversal
                    ? (line.BaseDebitAmount != 0 ? line.BaseDebitAmount : line.DebitAmount)
                    : (line.BaseCreditAmount != 0 ? line.BaseCreditAmount : line.CreditAmount);

                // Vendor is Credit-nature: Credit increases Balance owed to vendor, Debit decreases it
                vendor.Balance += (credit - debit);
                vendor.UpdatedAt = DateTime.UtcNow;

                context.VendorLedgers.Add(new VendorLedger
                {
                    VendorId = vendor.Id,
                    TransactionDate = entry.EntryDate,
                    TransactionType = isReversal ? $"{transactionType}-Reversal" : transactionType,
                    ReferenceNumber = entry.EntryNumber,
                    ReferenceId = entry.Id,
                    Debit = debit,
                    Credit = credit,
                    RunningBalance = vendor.Balance,
                    Notes = string.IsNullOrWhiteSpace(line.Description) ? entry.Description : line.Description,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }
    }

    public static async Task<PartyBalanceSource> GetBalanceSourceAsync(
        IERPDbContext context,
        CancellationToken cancellationToken = default)
    {
        var settings = await context.AccountingSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
        return settings?.PartyBalanceSource ?? PartyBalanceSource.StoredLedger;
    }

    /// <summary>
    /// Computes dynamic GL balances for Customers (Debit - Credit) from Posted JournalEntryLines.
    /// </summary>
    public static async Task<Dictionary<int, decimal>> ComputeDynamicCustomerBalancesAsync(
        IERPDbContext context,
        IEnumerable<int> customerIds,
        CancellationToken cancellationToken = default)
    {
        var ids = customerIds.Distinct().ToList();
        if (!ids.Any()) return new Dictionary<int, decimal>();

        var rows = await context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.CustomerId.HasValue && ids.Contains(l.CustomerId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted)
            .GroupBy(l => l.CustomerId!.Value)
            .Select(g => new
            {
                CustomerId = g.Key,
                Balance = g.Sum(x => x.BaseDebitAmount - x.BaseCreditAmount)
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.CustomerId, r => r.Balance);
    }

    /// <summary>
    /// Computes dynamic GL balances for Vendors (Credit - Debit) from Posted JournalEntryLines.
    /// </summary>
    public static async Task<Dictionary<int, decimal>> ComputeDynamicVendorBalancesAsync(
        IERPDbContext context,
        IEnumerable<int> vendorIds,
        CancellationToken cancellationToken = default)
    {
        var ids = vendorIds.Distinct().ToList();
        if (!ids.Any()) return new Dictionary<int, decimal>();

        var rows = await context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.VendorId.HasValue && ids.Contains(l.VendorId.Value)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted)
            .GroupBy(l => l.VendorId!.Value)
            .Select(g => new
            {
                VendorId = g.Key,
                Balance = g.Sum(x => x.BaseCreditAmount - x.BaseDebitAmount)
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.VendorId, r => r.Balance);
    }
}
