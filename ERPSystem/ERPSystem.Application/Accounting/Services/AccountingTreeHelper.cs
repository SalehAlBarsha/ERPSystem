using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Enums;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Services;

public static class AccountingTreeHelper
{
    private static readonly SemaphoreSlim _jeNumberLock = new(1, 1);

    public static DateTime EndOfDayExclusive(DateTime date) => date.Date.AddDays(1);

    /// <summary>
    /// Builds a lookup from every summary AccountId to all its leaf descendant AccountIds
    /// by traversing ParentAccountId relationships (with cycle protection).
    /// </summary>
    public static Dictionary<int, List<int>> BuildLeafDescendantsMap(IEnumerable<Account> accounts)
    {
        var all = accounts.ToList();
        var childrenMap = all
            .Where(a => a.ParentAccountId.HasValue)
            .GroupBy(a => a.ParentAccountId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var byId = all.ToDictionary(a => a.Id);
        var result = new Dictionary<int, List<int>>();

        foreach (var acc in all.Where(a => a.IsSummary))
        {
            var leaves = new List<int>();
            var visited = new HashSet<int> { acc.Id };
            var stack = new Stack<int>();
            stack.Push(acc.Id);

            while (stack.Count > 0)
            {
                var currentId = stack.Pop();
                if (!childrenMap.TryGetValue(currentId, out var children)) continue;
                foreach (var child in children)
                {
                    if (!visited.Add(child.Id)) continue;
                    if (!child.IsSummary)
                        leaves.Add(child.Id);
                    else
                        stack.Push(child.Id);
                }
            }

            result[acc.Id] = leaves;
        }

        return result;
    }

    public static List<int> GetAccountAndDescendantIds(IEnumerable<Account> accounts, int rootAccountId)
    {
        var all = accounts.ToList();
        var childrenMap = all
            .Where(a => a.ParentAccountId.HasValue)
            .GroupBy(a => a.ParentAccountId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(c => c.Id).ToList());

        var result = new List<int>();
        var visited = new HashSet<int>();
        var stack = new Stack<int>();
        stack.Push(rootAccountId);

        while (stack.Count > 0)
        {
            var id = stack.Pop();
            if (!visited.Add(id)) continue;
            result.Add(id);
            if (childrenMap.TryGetValue(id, out var children))
            {
                foreach (var cId in children)
                    stack.Push(cId);
            }
        }
        return result;
    }

    public static async Task<List<int>> GetCostCenterAndDescendantsAsync(
        IERPDbContext context,
        int parentCostCenterId,
        CancellationToken cancellationToken = default)
    {
        var allCostCenters = await context.CostCenters
            .AsNoTracking()
            .Select(c => new { c.Id, c.ParentId })
            .ToListAsync(cancellationToken);

        var childrenMap = allCostCenters
            .Where(c => c.ParentId.HasValue)
            .GroupBy(c => c.ParentId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());

        var result = new List<int>();
        var visited = new HashSet<int>();
        var stack = new Stack<int>();
        stack.Push(parentCostCenterId);

        while (stack.Count > 0)
        {
            var id = stack.Pop();
            if (!visited.Add(id)) continue;
            result.Add(id);
            if (childrenMap.TryGetValue(id, out var children))
            {
                foreach (var cId in children)
                    stack.Push(cId);
            }
        }

        return result;
    }

    public static async Task<FiscalPeriod> GetOpenFiscalPeriodAsync(
        IERPDbContext context,
        DateTime entryDate,
        CancellationToken cancellationToken = default)
    {
        var dateOnly = entryDate.Date;
        var periods = await context.FiscalPeriods
            .AsNoTracking()
            .Include(p => p.FiscalYear)
            .Where(p => p.StartDate <= dateOnly.AddDays(1) && p.EndDate >= dateOnly.AddDays(-1))
            .ToListAsync(cancellationToken);

        var period = periods.FirstOrDefault(p => p.StartDate.Date <= dateOnly && p.EndDate.Date >= dateOnly);
        if (period == null)
            throw new Exception($"لا توجد فترة مالية تغطي التاريخ {entryDate:yyyy/MM/dd}. يرجى إنشاء فترة مالية أولاً.");

        if (period.IsClosed || period.FiscalYear.IsClosed)
            throw new Exception($"الفترة المالية ({period.PeriodName}) أو السنة المالية ({period.FiscalYear.YearName}) مغلقة. لا يمكن تنفيذ العملية.");

        return period;
    }

    public static async Task<string> GetNextJournalEntryNumberAsync(
        IERPDbContext context,
        CancellationToken cancellationToken = default)
    {
        await _jeNumberLock.WaitAsync(cancellationToken);
        try
        {
            var maxNum = await GetCurrentMaxJournalEntryNumberAsync(context, cancellationToken);
            return $"JE-{(maxNum + 1):D6}";
        }
        finally
        {
            _jeNumberLock.Release();
        }
    }

    public static async Task<int> GetCurrentMaxJournalEntryNumberAsync(
        IERPDbContext context,
        CancellationToken cancellationToken = default)
    {
        var byLength = await context.JournalEntries
            .AsNoTracking()
            .Where(j => j.EntryNumber.StartsWith("JE-") && !j.EntryNumber.Substring(3).Contains("-"))
            .OrderByDescending(j => j.EntryNumber.Length)
            .ThenByDescending(j => j.EntryNumber)
            .Select(j => j.EntryNumber)
            .Take(50)
            .ToListAsync(cancellationToken);

        var recent = await context.JournalEntries
            .AsNoTracking()
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .OrderByDescending(j => j.Id)
            .Select(j => j.EntryNumber)
            .Take(50)
            .ToListAsync(cancellationToken);

        int maxNum = 0;
        foreach (var num in byLength.Concat(recent))
        {
            if (num.Length > 3 && int.TryParse(num.AsSpan(3), out int parsed) && parsed > maxNum)
            {
                maxNum = parsed;
            }
        }

        return maxNum;
    }

    public static async Task<int> GetCurrencyFractionDigitsAsync(
        IERPDbContext context,
        CancellationToken cancellationToken = default)
    {
        var setting = await context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "CurrencyFractionDigits", cancellationToken);

        return int.TryParse(setting?.Value, out int digits) && digits >= 0 && digits <= 6
            ? digits
            : 3;
    }

    /// <summary>
    /// Returns per-account (Debit, Credit) opening balance in base currency according to AccountingSettings.OpeningBalanceMode.
    /// When OpeningBalanceMode.AccountField is active and costCenterIds is specified, returns empty (account-level opening balances have no cost center).
    /// </summary>
    public static async Task<Dictionary<int, (decimal Debit, decimal Credit)>> GetOpeningBalancesByAccountAsync(
        IERPDbContext context,
        IEnumerable<Account> accounts,
        DateTime referenceDate,
        List<int>? costCenterIds,
        CancellationToken cancellationToken = default)
    {
        var settings = await context.AccountingSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        var mode = settings?.OpeningBalanceMode ?? OpeningBalanceMode.AccountField;
        var result = new Dictionary<int, (decimal Debit, decimal Credit)>();

        if (mode == OpeningBalanceMode.FiscalYearTable)
        {
            var dateOnly = referenceDate.Date;
            var years = await context.FiscalYears
                .AsNoTracking()
                .Where(y => y.StartDate <= dateOnly.AddDays(1))
                .OrderByDescending(y => y.StartDate)
                .ToListAsync(cancellationToken);

            var fiscalYear = years.FirstOrDefault(y => y.StartDate.Date <= dateOnly && y.EndDate.Date >= dateOnly)
                ?? years.FirstOrDefault(y => y.StartDate.Date <= dateOnly);

            if (fiscalYear != null)
            {
                var obQuery = context.FiscalYearOpeningBalances
                    .AsNoTracking()
                    .Where(ob => ob.FiscalYearId == fiscalYear.Id);

                if (costCenterIds != null)
                {
                    obQuery = obQuery.Where(ob => ob.CostCenterId.HasValue && costCenterIds.Contains(ob.CostCenterId.Value));
                }

                var grouped = await obQuery
                    .GroupBy(ob => ob.AccountId)
                    .Select(g => new
                    {
                        AccountId = g.Key,
                        Debit = g.Sum(x => x.DebitBalance),
                        Credit = g.Sum(x => x.CreditBalance)
                    })
                    .ToListAsync(cancellationToken);

                foreach (var g in grouped)
                {
                    result[g.AccountId] = (g.Debit, g.Credit);
                }
            }

            return result;
        }

        // AccountField mode: do not attribute global Account.OpeningBalance to specific CostCenters
        if (costCenterIds != null)
        {
            return result;
        }

        foreach (var acc in accounts.Where(a => !a.IsSummary && a.OpeningBalance != 0))
        {
            if (acc.AccountNature == AccountNature.Debit)
            {
                result[acc.Id] = acc.OpeningBalance >= 0
                    ? (acc.OpeningBalance, 0m)
                    : (0m, Math.Abs(acc.OpeningBalance));
            }
            else
            {
                result[acc.Id] = acc.OpeningBalance >= 0
                    ? (0m, acc.OpeningBalance)
                    : (Math.Abs(acc.OpeningBalance), 0m);
            }
        }

        return result;
    }

    public static async Task<DateTime?> GetOpeningBaselineStartDateAsync(
        IERPDbContext context,
        DateTime referenceDate,
        CancellationToken cancellationToken = default)
    {
        var settings = await context.AccountingSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if ((settings?.OpeningBalanceMode ?? OpeningBalanceMode.AccountField) != OpeningBalanceMode.FiscalYearTable)
            return null;

        var dateOnly = referenceDate.Date;
        var years = await context.FiscalYears
            .AsNoTracking()
            .OrderByDescending(y => y.StartDate)
            .ToListAsync(cancellationToken);

        var fiscalYear = years.FirstOrDefault(y => y.StartDate.Date <= dateOnly && y.EndDate.Date >= dateOnly)
            ?? years.FirstOrDefault(y => y.StartDate.Date <= dateOnly);

        return fiscalYear?.StartDate.Date;
    }

    /// <summary>
    /// In OpeningBalanceMode.FiscalYearTable mode, opening balances are read from FiscalYearOpeningBalances.
    /// Any linked OpeningJournalEntryId stored for audit reference must be excluded from movement aggregations
    /// to avoid double-counting.
    /// </summary>
    public static async Task<List<int>> GetExcludedOpeningJournalEntryIdsAsync(
        IERPDbContext context,
        CancellationToken cancellationToken = default)
    {
        var settings = await context.AccountingSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if ((settings?.OpeningBalanceMode ?? OpeningBalanceMode.AccountField) != OpeningBalanceMode.FiscalYearTable)
            return new List<int>();

        return await context.FiscalYears
            .AsNoTracking()
            .Where(y => y.OpeningJournalEntryId.HasValue)
            .Select(y => y.OpeningJournalEntryId!.Value)
            .ToListAsync(cancellationToken);
    }

    public static async Task<HashSet<int>?> GetAllowedAccountIdsAsync(
        IERPDbContext context,
        string? userId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId)) return null;

        var ids = await context.UserAccounts
            .AsNoTracking()
            .Where(ua => ua.UserId == userId)
            .Select(ua => ua.AccountId)
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    public static async Task<Dictionary<int, string>> BuildEntrySourceLookupAsync(
        IERPDbContext context,
        IEnumerable<int> entryIds,
        CancellationToken cancellationToken = default)
    {
        var ids = entryIds.Distinct().ToList();
        var result = new Dictionary<int, string>();
        if (!ids.Any()) return result;

        // Chunk by 1500 to avoid SQL Server's 2100-parameter limit on large statements
        const int batchSize = 1500;
        for (int offset = 0; offset < ids.Count; offset += batchSize)
        {
            var batch = ids.Skip(offset).Take(batchSize).ToList();

            var vouchers = await context.Vouchers
                .AsNoTracking()
                .Where(v => v.JournalEntryId.HasValue && batch.Contains(v.JournalEntryId.Value))
                .Select(v => new { JournalEntryId = v.JournalEntryId!.Value, v.VoucherType, v.VoucherNumber })
                .ToListAsync(cancellationToken);

            foreach (var v in vouchers)
            {
                var name = v.VoucherType == VoucherType.Receipt ? "سند قبض" : "سند صرف";
                result.TryAdd(v.JournalEntryId, $"{name} ({v.VoucherNumber})");
            }

            var movements = await context.InventoryMovements
                .AsNoTracking()
                .Where(im => im.JournalEntryId.HasValue && batch.Contains(im.JournalEntryId.Value))
                .Select(im => new { JournalEntryId = im.JournalEntryId!.Value, im.MovementType, im.MovementNumber })
                .ToListAsync(cancellationToken);

            foreach (var im in movements)
            {
                string mName = im.MovementType switch
                {
                    MovementType.GoodsReceipt => "إذن استلام",
                    MovementType.StockAddition => "إذن إضافة",
                    MovementType.GoodsIssue => "إذن صرف",
                    MovementType.StockTransfer => "تحويل مخزني",
                    MovementType.PurchaseReturn => "مرتد مشتريات",
                    MovementType.SalesReturn => "مرتد مبيعات",
                    MovementType.ShortageAdjustment => "تسوية عجز",
                    MovementType.OverageAdjustment => "تسوية فائض",
                    MovementType.OpeningBalance => "رصيد افتتاحي",
                    _ => "حركة مخزنية"
                };
                result.TryAdd(im.JournalEntryId, $"{mName} ({im.MovementNumber})");
            }

            var payrolls = await context.Payrolls
                .AsNoTracking()
                .Where(p => p.JournalEntryId.HasValue && batch.Contains(p.JournalEntryId.Value))
                .Select(p => new { JournalEntryId = p.JournalEntryId!.Value, p.PeriodName })
                .ToListAsync(cancellationToken);

            foreach (var p in payrolls)
            {
                result.TryAdd(p.JournalEntryId, $"مسير رواتب ({p.PeriodName})");
            }

            var salesInvoices = await context.SalesInvoices
                .AsNoTracking()
                .Where(si => si.JournalEntryId.HasValue && batch.Contains(si.JournalEntryId.Value))
                .Select(si => new { JournalEntryId = si.JournalEntryId!.Value, si.InvoiceNumber })
                .ToListAsync(cancellationToken);

            foreach (var si in salesInvoices)
            {
                result.TryAdd(si.JournalEntryId, $"فاتورة مبيعات ({si.InvoiceNumber})");
            }

            var purchaseInvoices = await context.PurchaseInvoices
                .AsNoTracking()
                .Where(pi => pi.JournalEntryId.HasValue && batch.Contains(pi.JournalEntryId.Value))
                .Select(pi => new { JournalEntryId = pi.JournalEntryId!.Value, pi.InvoiceNumber, pi.InvoiceType })
                .ToListAsync(cancellationToken);

            foreach (var pi in purchaseInvoices)
            {
                result.TryAdd(pi.JournalEntryId, pi.InvoiceType == Domain.Procurement.Enums.PurchaseInvoiceType.Return
                    ? $"مرتجع مشتريات ({pi.InvoiceNumber})"
                    : $"فاتورة مشتريات ({pi.InvoiceNumber})");
            }

            var posSalesSessions = await context.PosSessions
                .AsNoTracking()
                .Where(ps => ps.JournalEntryId.HasValue && batch.Contains(ps.JournalEntryId.Value))
                .Select(ps => new { JournalEntryId = ps.JournalEntryId!.Value, ps.SessionNumber })
                .ToListAsync(cancellationToken);

            foreach (var ps in posSalesSessions)
            {
                result.TryAdd(ps.JournalEntryId, $"وردية نقاط بيع - مبيعات ({ps.SessionNumber})");
            }

            var posCogsSessions = await context.PosSessions
                .AsNoTracking()
                .Where(ps => ps.CogsJournalEntryId.HasValue && batch.Contains(ps.CogsJournalEntryId.Value))
                .Select(ps => new { JournalEntryId = ps.CogsJournalEntryId!.Value, ps.SessionNumber })
                .ToListAsync(cancellationToken);

            foreach (var ps in posCogsSessions)
            {
                result.TryAdd(ps.JournalEntryId, $"وردية نقاط بيع - تكلفة ({ps.SessionNumber})");
            }
        }

        return result;
    }
}
