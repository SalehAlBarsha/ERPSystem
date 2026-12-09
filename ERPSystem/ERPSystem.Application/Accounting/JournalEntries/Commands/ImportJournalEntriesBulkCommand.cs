using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Text.Json;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class ImportJournalEntriesBulkCommand : IRequest<ExcelImportResult>
{
    public List<ParsedJournalEntryLineDto> Lines { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
}

public class ImportJournalEntriesBulkCommandHandler : IRequestHandler<ImportJournalEntriesBulkCommand, ExcelImportResult>
{
    private readonly JournalEntriesExcelImportService _importService;

    public ImportJournalEntriesBulkCommandHandler(JournalEntriesExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportJournalEntriesBulkCommand request, CancellationToken cancellationToken)
    {
        return await _importService.ImportAsync(
            request.Lines,
            request.FileName,
            request.ImportedBy,
            cancellationToken);
    }
}

public class JournalEntriesExcelImportService
{
    private readonly IERPDbContext _context;
    private readonly ILogger<JournalEntriesExcelImportService> _logger;
    private readonly IJournalEntryBulkInserter? _bulkInserter;

    public JournalEntriesExcelImportService(
        IERPDbContext context,
        ILogger<JournalEntriesExcelImportService> logger,
        IJournalEntryBulkInserter? bulkInserter = null)
    {
        _context = context;
        _logger = logger;
        _bulkInserter = bulkInserter;
    }

    public async Task<ExcelImportResult> ImportAsync(
        List<ParsedJournalEntryLineDto> lines,
        string fileName,
        string importedBy,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new ExcelImportResult
        {
            Success = true,
            TotalRows = lines.Count
        };

        var validLines = lines.Where(l => l.IsValid && !string.IsNullOrWhiteSpace(l.GroupKey)).ToList();
        if (!validLines.Any())
        {
            result.Success = false;
            result.Errors.Add("لا توجد سطور قيود صالحة للاستيراد.");
            return result;
        }

        // Preload all lookups ONCE (eliminates per-entry N+1 SQL round-trips)
        var accountMap = await _context.Accounts
            .AsNoTracking()
            .ToDictionaryAsync(
                a => a.AccountCode.Trim().ToLower(),
                a => (a.Id, a.AccountNameAr, a.IsSummary, a.IsActive),
                cancellationToken);

        var allCostCenters = await _context.CostCenters
            .AsNoTracking()
            .Select(c => new { c.Id, c.Code, c.NameAr, c.IsActive, c.ParentId })
            .ToListAsync(cancellationToken);

        var parentCcIds = allCostCenters
            .Where(c => c.ParentId.HasValue)
            .Select(c => c.ParentId!.Value)
            .ToHashSet();

        var costCenterMap = allCostCenters.ToDictionary(
            c => c.Code.Trim().ToLower(),
            c => (c.Id, c.NameAr, c.IsActive, parentCcIds.Contains(c.Id)));

        var customerMap = await _context.Customers
            .AsNoTracking()
            .ToDictionaryAsync(
                c => c.Code.Trim().ToLower(),
                c => (c.Id, c.NameAr, c.IsActive),
                cancellationToken);

        var vendorMap = await _context.Vendors
            .AsNoTracking()
            .ToDictionaryAsync(
                v => v.Code.Trim().ToLower(),
                v => (v.Id, v.NameAr, v.IsActive),
                cancellationToken);

        var currencies = await _context.Currencies
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var baseCurrency = currencies.FirstOrDefault(c => c.IsBaseCurrency);
        var currencyMap = currencies.ToDictionary(
            c => c.Code.Trim().ToLower(),
            c => (c.Id, c.ExchangeRate, c.IsBaseCurrency, c.IsActive));

        var periods = await _context.FiscalPeriods
            .AsNoTracking()
            .Include(p => p.FiscalYear)
            .Select(p => new
            {
                p.Id,
                p.StartDate,
                p.EndDate,
                p.IsClosed,
                p.PeriodName,
                YearIsClosed = p.FiscalYear.IsClosed,
                YearName = p.FiscalYear.YearName
            })
            .ToListAsync(cancellationToken);

        var fractionDigits = await AccountingTreeHelper.GetCurrencyFractionDigitsAsync(_context, cancellationToken);
        var startingMaxNum = await GetCurrentMaxJournalEntryNumberAsync(cancellationToken);

        var groups = validLines
            .GroupBy(l => l.GroupKey.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToList();

        var entriesToInsert = new List<JournalEntry>(groups.Count);
        var nowUtc = DateTime.UtcNow;

        foreach (var group in groups)
        {
            var groupKey = group.Key;
            var groupLines = group.ToList();

            try
            {
                if (groupLines.Count < 2)
                    throw new Exception($"القيد '{groupKey}' يجب أن يحتوي على سطرين على الأقل.");

                var entryDate = groupLines.FirstOrDefault(l => l.EntryDate.HasValue)?.EntryDate
                    ?? throw new Exception($"تاريخ القيد مفقود للمجموعة '{groupKey}'.");

                var dateOnly = entryDate.Date;
                var period = periods.FirstOrDefault(p => p.StartDate.Date <= dateOnly && p.EndDate.Date >= dateOnly);
                if (period == null)
                    throw new Exception($"لا توجد فترة مالية تغطي التاريخ {dateOnly:yyyy/MM/dd}.");
                if (period.IsClosed || period.YearIsClosed)
                    throw new Exception($"الفترة المالية ({period.PeriodName}) أو السنة المالية ({period.YearName}) مغلقة.");

                var description = groupLines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.EntryDescription))?.EntryDescription?.Trim();
                if (string.IsNullOrWhiteSpace(description))
                    throw new Exception($"البيان العام مطلوب للمجموعة '{groupKey}'.");

                var reference = groupLines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.Reference))?.Reference?.Trim();
                var currencyCode = groupLines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.CurrencyCode))?.CurrencyCode?.Trim();
                var requestedRate = groupLines.FirstOrDefault(l => l.ExchangeRate.HasValue)?.ExchangeRate ?? 0m;

                int currencyId;
                decimal exchangeRate;
                if (string.IsNullOrWhiteSpace(currencyCode))
                {
                    if (baseCurrency == null)
                        throw new Exception("لا توجد عملة أساسية. يرجى إضافة عملة من الإعدادات.");
                    currencyId = baseCurrency.Id;
                    exchangeRate = baseCurrency.ExchangeRate > 0 ? baseCurrency.ExchangeRate : 1m;
                }
                else
                {
                    if (!currencyMap.TryGetValue(currencyCode.ToLower(), out var curr))
                        throw new Exception($"العملة '{currencyCode}' غير موجودة للمجموعة '{groupKey}'.");
                    if (!curr.IsActive)
                        throw new Exception($"العملة '{currencyCode}' غير نشطة.");
                    currencyId = curr.Id;
                    exchangeRate = curr.IsBaseCurrency ? 1m : (requestedRate > 0 ? requestedRate : curr.ExchangeRate);
                    if (exchangeRate <= 0)
                        throw new Exception("سعر الصرف يجب أن يكون أكبر من صفر.");
                }

                var lineInputs = new List<JournalEntryLineInput>(groupLines.Count);
                decimal totalDebit = 0m;
                decimal totalCredit = 0m;

                foreach (var line in groupLines)
                {
                    if (line.DebitAmount < 0 || line.CreditAmount < 0)
                        throw new Exception("لا يمكن إدخال مبالغ سالبة في سطور القيد.");
                    if (line.DebitAmount > 0 && line.CreditAmount > 0)
                        throw new Exception("كل سطر يجب أن يكون إما مدين أو دائن وليس الاثنين معاً.");
                    if (line.DebitAmount == 0 && line.CreditAmount == 0)
                        throw new Exception("كل سطر يجب أن يحتوي على مبلغ مدين أو دائن أكبر من صفر.");

                    if (!accountMap.TryGetValue(line.AccountCode.Trim().ToLower(), out var acc))
                        throw new Exception($"الحساب '{line.AccountCode}' غير موجود في المجموعة '{groupKey}'.");
                    if (acc.IsSummary)
                        throw new Exception($"لا يمكن الترحيل على حساب تجميعي ({acc.AccountNameAr}).");
                    if (!acc.IsActive)
                        throw new Exception($"الحساب '{acc.AccountNameAr}' غير نشط.");

                    int? costCenterId = null;
                    if (!string.IsNullOrWhiteSpace(line.CostCenterCode))
                    {
                        if (!costCenterMap.TryGetValue(line.CostCenterCode.Trim().ToLower(), out var cc))
                            throw new Exception($"مركز التكلفة '{line.CostCenterCode}' غير موجود في المجموعة '{groupKey}'.");
                        if (!cc.IsActive)
                            throw new Exception($"مركز التكلفة '{cc.NameAr}' غير نشط.");
                        if (cc.Item4)
                            throw new Exception($"لا يمكن الترحيل على مركز تكلفة رئيسي ({cc.NameAr}).");
                        costCenterId = cc.Id;
                    }

                    int? customerId = null;
                    if (!string.IsNullOrWhiteSpace(line.CustomerCode))
                    {
                        if (!customerMap.TryGetValue(line.CustomerCode.Trim().ToLower(), out var cust))
                            throw new Exception($"العميل '{line.CustomerCode}' غير موجود في المجموعة '{groupKey}'.");
                        if (!cust.IsActive)
                            throw new Exception($"العميل '{cust.NameAr}' غير نشط.");
                        customerId = cust.Id;
                    }

                    int? vendorId = null;
                    if (!string.IsNullOrWhiteSpace(line.VendorCode))
                    {
                        if (!vendorMap.TryGetValue(line.VendorCode.Trim().ToLower(), out var vend))
                            throw new Exception($"المورد '{line.VendorCode}' غير موجود في المجموعة '{groupKey}'.");
                        if (!vend.IsActive)
                            throw new Exception($"المورد '{vend.NameAr}' غير نشط.");
                        vendorId = vend.Id;
                    }

                    if (customerId.HasValue && vendorId.HasValue)
                        throw new Exception("لا يمكن ربط السطر بعميل ومورد في نفس الوقت.");

                    totalDebit += line.DebitAmount;
                    totalCredit += line.CreditAmount;

                    lineInputs.Add(new JournalEntryLineInput
                    {
                        AccountId = acc.Id,
                        DebitAmount = line.DebitAmount,
                        CreditAmount = line.CreditAmount,
                        Description = line.LineDescription?.Trim(),
                        CostCenterId = costCenterId,
                        CustomerId = customerId,
                        VendorId = vendorId
                    });
                }

                if (totalDebit != totalCredit)
                    throw new Exception($"القيد غير متوازن. إجمالي المدين ({totalDebit:N2}) لا يساوي إجمالي الدائن ({totalCredit:N2}).");
                if (totalDebit <= 0)
                    throw new Exception("إجمالي القيد يجب أن يكون أكبر من صفر.");

                startingMaxNum++;
                entriesToInsert.Add(new JournalEntry
                {
                    EntryNumber = $"JE-{startingMaxNum:D6}",
                    EntryDate = entryDate,
                    Description = description.Length <= 500 ? description : description[..500],
                    Reference = reference != null && reference.Length > 100 ? reference[..100] : reference,
                    Status = JournalEntryStatus.Draft,
                    FiscalPeriodId = period.Id,
                    CurrencyId = currencyId,
                    ExchangeRate = exchangeRate,
                    CreatedBy = importedBy,
                    CreatedAt = nowUtc,
                    Lines = JournalEntryValidationHelper.BuildBalancedLines(lineInputs, exchangeRate, fractionDigits)
                });
            }
            catch (Exception ex)
            {
                result.Errors.Add($"خطأ في القيد '{groupKey}': {ex.Message}");
                result.SkippedCount++;
                _logger.LogWarning(ex, "[JournalEntries] خطأ عند استيراد القيد '{GroupKey}'", groupKey);
            }
        }

        if (entriesToInsert.Count == 0)
        {
            result.Success = false;
        }
        else
        {
            try
            {
                if (_bulkInserter != null)
                {
                    var bulkRes = await _bulkInserter.BulkInsertAsync(entriesToInsert, null, cancellationToken);
                    result.ImportedCount = bulkRes.EntriesInserted;
                }
                else
                {
                    // Chunked EF Core fallback (used in unit tests without SqlBulkCopy)
                    const int chunkSize = 2000;
                    for (int i = 0; i < entriesToInsert.Count; i += chunkSize)
                    {
                        var chunk = entriesToInsert.Skip(i).Take(chunkSize).ToList();
                        _context.JournalEntries.AddRange(chunk);
                        await _context.SaveChangesAsync(cancellationToken);
                        result.ImportedCount += chunk.Count;
                    }
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ImportedCount = 0;
                result.Errors.Add($"حدث خطأ أثناء حفظ القيود: {ex.Message}");
                _logger.LogError(ex, "[JournalEntries] فشل استيراد القيود — تم التراجع (Rollback)");
            }
        }

        sw.Stop();
        result.Duration = sw.Elapsed;

        try
        {
            var log = new Domain.Common.Entities.ExcelImportLog
            {
                ModuleName = "JournalEntries",
                FileName = fileName,
                TotalRows = result.TotalRows,
                ImportedCount = result.ImportedCount,
                UpdatedCount = result.UpdatedCount,
                FailedCount = result.SkippedCount,
                ErrorsSummary = result.Errors.Any() ? JsonSerializer.Serialize(result.Errors.Take(50)) : null,
                ImportedBy = importedBy,
                ImportedAt = DateTime.UtcNow,
                DurationSeconds = result.Duration.TotalSeconds,
                Success = result.Success
            };
            _context.ExcelImportLogs.Add(log);
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[JournalEntries] فشل حفظ سجل الاستيراد (Audit Log)");
        }

        return result;
    }

    private async Task<int> GetCurrentMaxJournalEntryNumberAsync(CancellationToken cancellationToken)
    {
        var existingNumbers = await _context.JournalEntries
            .AsNoTracking()
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .OrderByDescending(j => j.EntryNumber.Length)
            .ThenByDescending(j => j.EntryNumber)
            .Select(j => j.EntryNumber)
            .Take(20)
            .ToListAsync(cancellationToken);

        int maxNum = 0;
        foreach (var num in existingNumbers)
        {
            var parts = num.Split('-');
            if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed) && parsed > maxNum)
                maxNum = parsed;
        }
        return maxNum;
    }
}
