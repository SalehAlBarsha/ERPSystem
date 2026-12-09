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
    public Action<int, int>? ProgressCallback { get; set; }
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
            request.ProgressCallback,
            cancellationToken);
    }
}

public class JournalEntriesExcelImportService
{
    private readonly IERPDbContext _context;
    private readonly ILogger<JournalEntriesExcelImportService> _logger;

    public JournalEntriesExcelImportService(IERPDbContext context, ILogger<JournalEntriesExcelImportService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ExcelImportResult> ImportAsync(
        List<ParsedJournalEntryLineDto> lines,
        string fileName,
        string importedBy,
        Action<int, int>? progressCallback = null,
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

        var accountMap = await _context.Accounts
            .AsNoTracking()
            .ToDictionaryAsync(a => a.AccountCode.Trim().ToLower(), a => a.Id, cancellationToken);

        var costCenterMap = await _context.CostCenters
            .AsNoTracking()
            .ToDictionaryAsync(c => c.Code.Trim().ToLower(), c => c.Id, cancellationToken);

        var customerMap = await _context.Customers
            .AsNoTracking()
            .ToDictionaryAsync(c => c.Code.Trim().ToLower(), c => c.Id, cancellationToken);

        var vendorMap = await _context.Vendors
            .AsNoTracking()
            .ToDictionaryAsync(v => v.Code.Trim().ToLower(), v => v.Id, cancellationToken);

        var currencyMap = await _context.Currencies
            .AsNoTracking()
            .ToDictionaryAsync(c => c.Code.Trim().ToLower(), c => c.Id, cancellationToken);

        var groups = validLines
            .GroupBy(l => l.GroupKey.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToList();

        using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var processedEntries = 0;
            var processedRows = 0;
            foreach (var group in groups)
            {
                var groupKey = group.Key;
                var groupLines = group.ToList();

                try
                {
                    var entryDate = groupLines.FirstOrDefault(l => l.EntryDate.HasValue)?.EntryDate
                        ?? throw new Exception($"تاريخ القيد مفقود للمجموعة '{groupKey}'.");

                    var description = groupLines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.EntryDescription))?.EntryDescription?.Trim();
                    if (string.IsNullOrWhiteSpace(description))
                        throw new Exception($"البيان العام مطلوب للمجموعة '{groupKey}'.");

                    var reference = groupLines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.Reference))?.Reference?.Trim();
                    var currencyCode = groupLines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.CurrencyCode))?.CurrencyCode?.Trim();
                    var requestedRate = groupLines.FirstOrDefault(l => l.ExchangeRate.HasValue)?.ExchangeRate ?? 0m;

                    int requestedCurrencyId = 0;
                    if (!string.IsNullOrWhiteSpace(currencyCode))
                    {
                        if (!currencyMap.TryGetValue(currencyCode.ToLower(), out requestedCurrencyId))
                            throw new Exception($"العملة '{currencyCode}' غير موجودة للمجموعة '{groupKey}'.");
                    }

                    var lineInputs = new List<JournalEntryLineInput>();
                    foreach (var line in groupLines)
                    {
                        if (!accountMap.TryGetValue(line.AccountCode.Trim().ToLower(), out var accountId))
                            throw new Exception($"الحساب '{line.AccountCode}' غير موجود في المجموعة '{groupKey}'.");

                        int? costCenterId = null;
                        if (!string.IsNullOrWhiteSpace(line.CostCenterCode))
                        {
                            if (!costCenterMap.TryGetValue(line.CostCenterCode.Trim().ToLower(), out var ccId))
                                throw new Exception($"مركز التكلفة '{line.CostCenterCode}' غير موجود في المجموعة '{groupKey}'.");
                            costCenterId = ccId;
                        }

                        int? customerId = null;
                        if (!string.IsNullOrWhiteSpace(line.CustomerCode))
                        {
                            if (!customerMap.TryGetValue(line.CustomerCode.Trim().ToLower(), out var cId))
                                throw new Exception($"العميل '{line.CustomerCode}' غير موجود في المجموعة '{groupKey}'.");
                            customerId = cId;
                        }

                        int? vendorId = null;
                        if (!string.IsNullOrWhiteSpace(line.VendorCode))
                        {
                            if (!vendorMap.TryGetValue(line.VendorCode.Trim().ToLower(), out var vId))
                                throw new Exception($"المورد '{line.VendorCode}' غير موجود في المجموعة '{groupKey}'.");
                            vendorId = vId;
                        }

                        lineInputs.Add(new JournalEntryLineInput
                        {
                            AccountId = accountId,
                            DebitAmount = line.DebitAmount,
                            CreditAmount = line.CreditAmount,
                            Description = line.LineDescription?.Trim(),
                            CostCenterId = costCenterId,
                            CustomerId = customerId,
                            VendorId = vendorId
                        });
                    }

                    await JournalEntryValidationHelper.ValidateLinesAsync(_context, lineInputs, cancellationToken);
                    var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, entryDate, cancellationToken);
                    var (currencyId, exchangeRate, fractionDigits) =
                        await JournalEntryValidationHelper.ValidateAndBuildCurrencyAsync(_context, requestedCurrencyId, requestedRate, cancellationToken);
                    var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);

                    var entry = new JournalEntry
                    {
                        EntryNumber = entryNumber,
                        EntryDate = entryDate,
                        Description = description,
                        Reference = reference,
                        Status = JournalEntryStatus.Draft,
                        FiscalPeriodId = fiscalPeriod.Id,
                        CurrencyId = currencyId,
                        ExchangeRate = exchangeRate,
                        CreatedAt = DateTime.UtcNow,
                        Lines = JournalEntryValidationHelper.BuildBalancedLines(lineInputs, exchangeRate, fractionDigits)
                    };

                    _context.JournalEntries.Add(entry);
                    await _context.SaveChangesAsync(cancellationToken);
                    result.ImportedCount++;
                }
                catch (Exception ex)
                {
                    result.Errors.Add($"خطأ في القيد '{groupKey}': {ex.Message}");
                    result.SkippedCount++;
                    _logger.LogWarning(ex, "[JournalEntries] خطأ عند استيراد القيد '{GroupKey}'", groupKey);
                }
                finally
                {
                    processedEntries++;
                    processedRows += groupLines.Count;
                    progressCallback?.Invoke(processedEntries, processedRows);
                }
            }

            if (result.ImportedCount == 0 && result.Errors.Any())
            {
                await transaction.RollbackAsync(cancellationToken);
                result.Success = false;
            }
            else
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            result.Success = false;
            result.Errors.Add($"حدث خطأ أثناء حفظ القيود: {ex.Message}");
            _logger.LogError(ex, "[JournalEntries] فشل استيراد القيود — تم التراجع (Rollback)");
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
}
