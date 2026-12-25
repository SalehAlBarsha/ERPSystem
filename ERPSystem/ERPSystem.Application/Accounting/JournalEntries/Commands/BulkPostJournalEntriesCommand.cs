using System.Diagnostics;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class BulkPostJournalEntriesCommand : IRequest<BulkPostJournalEntriesResult>
{
    public List<int> EntryIds { get; set; } = new();
    public bool PostAllMatchingDrafts { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public class BulkPostJournalEntriesResult
{
    public int PostedCount { get; set; }
    public int FailedCount { get; set; }
    public double DurationSeconds { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class BulkPostJournalEntriesCommandHandler : IRequestHandler<BulkPostJournalEntriesCommand, BulkPostJournalEntriesResult>
{
    private const int ChunkSize = 2000;
    private const int MaxStoredErrors = 100;

    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;
    private readonly ILogger<BulkPostJournalEntriesCommandHandler>? _logger;

    public BulkPostJournalEntriesCommandHandler(
        IERPDbContext context,
        ICurrentUserService? currentUserService = null,
        ILogger<BulkPostJournalEntriesCommandHandler>? logger = null)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<BulkPostJournalEntriesResult> Handle(BulkPostJournalEntriesCommand request, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var result = new BulkPostJournalEntriesResult();

        List<int> ids;
        if (request.PostAllMatchingDrafts)
        {
            var query = _context.JournalEntries
                .AsNoTracking()
                .Where(j => j.Status == JournalEntryStatus.Draft);

            if (request.FromDate.HasValue)
                query = query.Where(j => j.EntryDate >= request.FromDate.Value.Date);
            if (request.ToDate.HasValue)
                query = query.Where(j => j.EntryDate < AccountingTreeHelper.EndOfDayExclusive(request.ToDate.Value));

            ids = await query.OrderBy(j => j.Id).Select(j => j.Id).ToListAsync(cancellationToken);
        }
        else
        {
            ids = request.EntryIds?.Distinct().ToList() ?? new List<int>();
        }

        if (!ids.Any())
        {
            result.Errors.Add("لا توجد قيود مسودة مطابقة للترحيل.");
            sw.Stop();
            result.DurationSeconds = Math.Round(sw.Elapsed.TotalSeconds, 2);
            return result;
        }

        // Preload global metadata ONCE
        var accountsMap = await _context.Accounts
            .AsNoTracking()
            .Select(a => new { a.Id, a.IsSummary, a.IsActive })
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var balanceSource = await PartyBalanceService.GetBalanceSourceAsync(_context, cancellationToken);
        var postedBy = _currentUserService?.Username ?? "System";
        var nowUtc = DateTime.UtcNow;
        bool supportsSetBasedUpdate = _context.Database.ProviderName?.Contains("InMemory", StringComparison.OrdinalIgnoreCase) != true;

        void AddError(string err)
        {
            result.FailedCount++;
            if (result.Errors.Count < MaxStoredErrors)
                result.Errors.Add(err);
        }

        for (int offset = 0; offset < ids.Count; offset += ChunkSize)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var chunkIds = ids.Skip(offset).Take(ChunkSize).ToList();

            // Load entries in this chunk with lines and fiscal period/year
            var entries = await _context.JournalEntries
                .Include(j => j.Lines)
                .Include(j => j.FiscalPeriod)
                    .ThenInclude(p => p.FiscalYear)
                .Where(j => chunkIds.Contains(j.Id))
                .ToListAsync(cancellationToken);

            var entryById = entries.ToDictionary(e => e.Id);
            foreach (var missingId in chunkIds.Where(id => !entryById.ContainsKey(id)))
            {
                AddError($"القيد #{missingId}: القيد غير موجود.");
            }

            // Batch-check linked module transactions for the whole chunk (4 queries instead of 4 * N)
            var voucherEntryIds = (await _context.Vouchers
                .AsNoTracking()
                .Where(v => v.JournalEntryId.HasValue && chunkIds.Contains(v.JournalEntryId.Value))
                .Select(v => v.JournalEntryId!.Value)
                .ToListAsync(cancellationToken)).ToHashSet();

            var salesEntryIds = (await _context.SalesInvoices
                .AsNoTracking()
                .Where(i => i.JournalEntryId.HasValue && chunkIds.Contains(i.JournalEntryId.Value))
                .Select(i => i.JournalEntryId!.Value)
                .ToListAsync(cancellationToken)).ToHashSet();

            var clearingEntryIds = (await _context.ClearingTransactions
                .AsNoTracking()
                .Where(c => c.JournalEntryId.HasValue && chunkIds.Contains(c.JournalEntryId.Value))
                .Select(c => c.JournalEntryId!.Value)
                .ToListAsync(cancellationToken)).ToHashSet();

            var tradeInEntryIds = (await _context.TradeInTransactions
                .AsNoTracking()
                .Where(t => t.JournalEntryId.HasValue && chunkIds.Contains(t.JournalEntryId.Value))
                .Select(t => t.JournalEntryId!.Value)
                .ToListAsync(cancellationToken)).ToHashSet();

            var validEntries = new List<JournalEntry>(entries.Count);
            foreach (var entry in entries)
            {
                if (entry.Status == JournalEntryStatus.Posted)
                {
                    AddError($"القيد #{entry.Id}: القيد مرحّل بالفعل.");
                    continue;
                }
                if (entry.Status == JournalEntryStatus.Voided)
                {
                    AddError($"القيد #{entry.Id}: لا يمكن ترحيل قيد ملغي.");
                    continue;
                }
                if (entry.FiscalPeriod == null || entry.FiscalPeriod.IsClosed || entry.FiscalPeriod.FiscalYear.IsClosed)
                {
                    AddError($"القيد #{entry.Id}: لا يمكن ترحيل قيد في فترة مالية أو سنة مالية مغلقة.");
                    continue;
                }
                if (entry.Lines == null || entry.Lines.Count < 2)
                {
                    AddError($"القيد #{entry.Id}: القيد يجب أن يحتوي على سطرين على الأقل قبل الترحيل.");
                    continue;
                }

                var totalDebit = entry.Lines.Sum(l => l.DebitAmount);
                var totalCredit = entry.Lines.Sum(l => l.CreditAmount);
                if (totalDebit != totalCredit || totalDebit <= 0)
                {
                    AddError($"القيد #{entry.Id}: القيد غير متوازن. لا يمكن الترحيل.");
                    continue;
                }

                var totalBaseDebit = entry.Lines.Sum(l => l.BaseDebitAmount);
                var totalBaseCredit = entry.Lines.Sum(l => l.BaseCreditAmount);
                if (totalBaseDebit != totalBaseCredit)
                {
                    AddError($"القيد #{entry.Id}: القيد غير متوازن بعملة الأساس. لا يمكن الترحيل.");
                    continue;
                }

                bool invalidAccount = false;
                foreach (var l in entry.Lines)
                {
                    if (!accountsMap.TryGetValue(l.AccountId, out var acc) || acc.IsSummary || !acc.IsActive)
                    {
                        invalidAccount = true;
                        break;
                    }
                }
                if (invalidAccount)
                {
                    AddError($"القيد #{entry.Id}: لا يمكن الترحيل على حساب تجميعي أو غير نشط.");
                    continue;
                }

                validEntries.Add(entry);
            }

            if (!validEntries.Any())
                continue;

            var pureEntries = new List<JournalEntry>();
            var complexEntries = new List<JournalEntry>();

            foreach (var entry in validEntries)
            {
                bool isVoucher = voucherEntryIds.Contains(entry.Id);
                bool hasPartyLines = balanceSource == PartyBalanceSource.StoredLedger &&
                                     entry.Lines.Any(l => l.CustomerId.HasValue || l.VendorId.HasValue);

                if (isVoucher || hasPartyLines)
                    complexEntries.Add(entry);
                else
                    pureEntries.Add(entry);
            }

            // Fast set-based UPDATE for pure GL entries on SQL Server
            if (pureEntries.Any())
            {
                if (supportsSetBasedUpdate)
                {
                    var pureIds = pureEntries.Select(e => e.Id).ToList();
                    await _context.JournalEntries
                        .Where(j => pureIds.Contains(j.Id))
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(j => j.Status, JournalEntryStatus.Posted)
                            .SetProperty(j => j.PostedAt, nowUtc)
                            .SetProperty(j => j.PostedBy, postedBy), cancellationToken);
                    result.PostedCount += pureIds.Count;
                }
                else
                {
                    foreach (var entry in pureEntries)
                    {
                        entry.Status = JournalEntryStatus.Posted;
                        entry.PostedAt = nowUtc;
                        entry.PostedBy = postedBy;
                    }
                    await _context.SaveChangesAsync(cancellationToken);
                    result.PostedCount += pureEntries.Count;
                }
            }

            // Handle entries with Customer/Vendor ledgers or Voucher allocations
            if (complexEntries.Any())
            {
                foreach (var entry in complexEntries)
                {
                    try
                    {
                        entry.Status = JournalEntryStatus.Posted;
                        entry.PostedAt = nowUtc;
                        entry.PostedBy = postedBy;

                        bool isVoucher = voucherEntryIds.Contains(entry.Id);
                        bool isSalesOrOther = !isVoucher && (
                            salesEntryIds.Contains(entry.Id) ||
                            clearingEntryIds.Contains(entry.Id) ||
                            tradeInEntryIds.Contains(entry.Id));

                        if (!isSalesOrOther)
                        {
                            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(
                                _context,
                                entry,
                                isReversal: false,
                                isVoucher ? "Voucher" : "JournalEntry",
                                cancellationToken);
                        }

                        if (isVoucher)
                        {
                            await VoucherAllocationHelper.ApplyByJournalEntryIdAsync(_context, entry.Id, isReversal: false, cancellationToken);
                        }

                        await _context.SaveChangesAsync(cancellationToken);
                        result.PostedCount++;
                    }
                    catch (Exception ex)
                    {
                        RevertPendingChanges();
                        AddError($"القيد #{entry.Id}: {ex.Message}");
                        _logger?.LogWarning(ex, "BulkPost failed for JournalEntry {EntryId}", entry.Id);
                    }
                }
            }
        }

        sw.Stop();
        result.DurationSeconds = Math.Round(sw.Elapsed.TotalSeconds, 2);
        return result;

        void RevertPendingChanges()
        {
            foreach (var changed in _context.ChangeTracker.Entries().ToList())
            {
                switch (changed.State)
                {
                    case EntityState.Added:
                        changed.State = EntityState.Detached;
                        break;
                    case EntityState.Modified:
                        changed.CurrentValues.SetValues(changed.OriginalValues);
                        changed.State = EntityState.Unchanged;
                        break;
                    case EntityState.Deleted:
                        changed.State = EntityState.Unchanged;
                        break;
                }
            }
        }
    }
}
