using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Services;

public static class PartySubledgerHelper
{
    public static IQueryable<Customer> ApplyCustomerRls(IQueryable<Customer> query, IERPDbContext context, string? userId)
    {
        if (string.IsNullOrEmpty(userId)) return query;
        return query.Where(c =>
            (c.CategoryId != null && context.UserCustomerCategories.Any(uc => uc.CustomerCategoryId == c.CategoryId && uc.UserId == userId)) ||
            context.UserCustomers.Any(u => u.CustomerId == c.Id && u.UserId == userId));
    }

    public static async Task<bool> CanAccessCustomerAsync(IERPDbContext context, Customer customer, string? userId, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(userId)) return true;
        if (customer.CategoryId.HasValue &&
            await context.UserCustomerCategories.AsNoTracking().AnyAsync(uc => uc.CustomerCategoryId == customer.CategoryId.Value && uc.UserId == userId, ct))
            return true;
        return await context.UserCustomers.AsNoTracking().AnyAsync(u => u.CustomerId == customer.Id && u.UserId == userId, ct);
    }

    public static IQueryable<Vendor> ApplyVendorRls(IQueryable<Vendor> query, IERPDbContext context, string? userId)
    {
        if (string.IsNullOrEmpty(userId)) return query;
        return query.Where(v =>
            (v.CategoryId != null && context.UserVendorCategories.Any(uv => uv.VendorCategoryId == v.CategoryId && uv.UserId == userId)) ||
            context.UserVendors.Any(u => u.VendorId == v.Id && u.UserId == userId));
    }

    public static async Task<bool> CanAccessVendorAsync(IERPDbContext context, Vendor vendor, string? userId, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(userId)) return true;
        if (vendor.CategoryId.HasValue &&
            await context.UserVendorCategories.AsNoTracking().AnyAsync(uv => uv.VendorCategoryId == vendor.CategoryId.Value && uv.UserId == userId, ct))
            return true;
        return await context.UserVendors.AsNoTracking().AnyAsync(u => u.VendorId == vendor.Id && u.UserId == userId, ct);
    }

    public static async Task<Dictionary<int, (decimal Debit, decimal Credit)>> GetDedicatedCustomerOpeningBalancesAsync(
        IERPDbContext context,
        IEnumerable<Customer> customers,
        DateTime referenceDate,
        int? costCenterId,
        CancellationToken ct = default)
    {
        var customerList = customers.ToList();
        var result = new Dictionary<int, (decimal Debit, decimal Credit)>();
        if (!customerList.Any()) return result;

        var defaultAccSetting = await context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "DefaultCustomerAccountId", ct);
        int? defaultAccountId = int.TryParse(defaultAccSetting?.Value, out var defId) ? defId : null;

        var candidateAccIds = customerList.Where(c => c.AccountId.HasValue).Select(c => c.AccountId!.Value).Distinct().ToList();
        if (!candidateAccIds.Any()) return result;

        // Check sharing across ALL customers in the database, not only filtered subset
        var usageCounts = await context.Customers
            .AsNoTracking()
            .Where(c => c.AccountId.HasValue && candidateAccIds.Contains(c.AccountId.Value))
            .GroupBy(c => c.AccountId!.Value)
            .Select(g => new { AccountId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.AccountId, x => x.Count, ct);

        var dedicatedCustomers = customerList
            .Where(c => c.AccountId.HasValue
                        && c.Account != null
                        && c.AccountId.Value != defaultAccountId
                        && usageCounts.TryGetValue(c.AccountId.Value, out var count)
                        && count == 1)
            .ToList();

        if (!dedicatedCustomers.Any()) return result;

        var dedicatedAccounts = dedicatedCustomers.Select(c => c.Account!).DistinctBy(a => a.Id).ToList();
        var accountOpeningMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(
            context,
            dedicatedAccounts,
            referenceDate,
            costCenterId.HasValue ? new List<int> { costCenterId.Value } : null,
            ct);

        foreach (var c in dedicatedCustomers)
        {
            if (accountOpeningMap.TryGetValue(c.AccountId!.Value, out var ob))
            {
                result[c.Id] = ob;
            }
        }

        return result;
    }

    public static async Task<Dictionary<int, (decimal Debit, decimal Credit)>> GetDedicatedVendorOpeningBalancesAsync(
        IERPDbContext context,
        IEnumerable<Vendor> vendors,
        DateTime referenceDate,
        int? costCenterId,
        CancellationToken ct = default)
    {
        var vendorList = vendors.ToList();
        var result = new Dictionary<int, (decimal Debit, decimal Credit)>();
        if (!vendorList.Any()) return result;

        var defaultAccSetting = await context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "DefaultVendorAccountId", ct);
        int? defaultAccountId = int.TryParse(defaultAccSetting?.Value, out var defId) ? defId : null;

        var candidateAccIds = vendorList.Where(v => v.AccountId.HasValue).Select(v => v.AccountId!.Value).Distinct().ToList();
        if (!candidateAccIds.Any()) return result;

        // Check sharing across ALL vendors in the database
        var usageCounts = await context.Vendors
            .AsNoTracking()
            .Where(v => v.AccountId.HasValue && candidateAccIds.Contains(v.AccountId.Value))
            .GroupBy(v => v.AccountId!.Value)
            .Select(g => new { AccountId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.AccountId, x => x.Count, ct);

        var dedicatedVendors = vendorList
            .Where(v => v.AccountId.HasValue
                        && v.Account != null
                        && v.AccountId.Value != defaultAccountId
                        && usageCounts.TryGetValue(v.AccountId.Value, out var count)
                        && count == 1)
            .ToList();

        if (!dedicatedVendors.Any()) return result;

        var dedicatedAccounts = dedicatedVendors.Select(v => v.Account!).DistinctBy(a => a.Id).ToList();
        var accountOpeningMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(
            context,
            dedicatedAccounts,
            referenceDate,
            costCenterId.HasValue ? new List<int> { costCenterId.Value } : null,
            ct);

        foreach (var v in dedicatedVendors)
        {
            if (accountOpeningMap.TryGetValue(v.AccountId!.Value, out var ob))
            {
                result[v.Id] = ob;
            }
        }

        return result;
    }

    public static async Task<string> ResolveJournalSourceDescriptionAsync(
        Dictionary<int, Voucher> voucherLookup,
        JournalEntry entry)
    {
        await Task.CompletedTask;
        if (voucherLookup.TryGetValue(entry.Id, out var v))
        {
            return $"{(v.VoucherType == VoucherType.Receipt ? "سند قبض" : "سند صرف")} ({v.VoucherNumber})";
        }
        return $"قيد يومية ({entry.EntryNumber})";
    }
}
