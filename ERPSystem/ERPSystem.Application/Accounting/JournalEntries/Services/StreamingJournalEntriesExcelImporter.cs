using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Accounting.JournalEntries.Services;

/// <summary>
/// High-throughput, low-memory SAX streaming importer for huge Journal Entries Excel files (500,000+ rows).
/// Uses DocumentFormat.OpenXml.OpenXmlReader (no ClosedXML DOM overhead), 100% preloaded in-memory lookups,
/// and SqlBulkCopy via IJournalEntryBulkInserter.
/// </summary>
public sealed class StreamingJournalEntriesExcelImporter
{
    private const int MaxStoredErrors = 100;
    private readonly IERPDbContext _context;
    private readonly IJournalEntryBulkInserter? _bulkInserter;
    private readonly ILogger<StreamingJournalEntriesExcelImporter> _logger;

    public StreamingJournalEntriesExcelImporter(
        IERPDbContext context,
        ILogger<StreamingJournalEntriesExcelImporter> logger,
        IJournalEntryBulkInserter? bulkInserter = null)
    {
        _context = context;
        _logger = logger;
        _bulkInserter = bulkInserter;
    }

    public async Task<JournalImportJobStatusDto> ImportFromFileAsync(
        string filePath,
        string originalFileName,
        string importedBy,
        bool skipInvalidEntries = false,
        Action<JournalImportJobStatusDto>? onProgress = null,
        CancellationToken cancellationToken = default,
        bool autoPost = false)
    {
        var sw = Stopwatch.StartNew();
        var status = new JournalImportJobStatusDto
        {
            FileName = originalFileName,
            State = "Reading",
            PhaseMessage = "جاري تحميل بيانات الدليل والفترات المالية...",
            ProgressPercent = 2
        };

        void Emit()
        {
            status.ElapsedSeconds = Math.Round(sw.Elapsed.TotalSeconds, 1);
            onProgress?.Invoke(status);
        }

        Emit();

        try
        {
            // 1. Preload all reference lookups ONCE (zero DB queries per row/entry)
            var accounts = await _context.Accounts
                .AsNoTracking()
                .Select(a => new { a.Id, a.AccountCode, a.AccountNameAr, a.IsSummary, a.IsActive })
                .ToListAsync(cancellationToken);

            var accountMap = new Dictionary<string, (int Id, string NameAr, bool IsSummary, bool IsActive)>(accounts.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var a in accounts)
            {
                var key = a.AccountCode.Trim();
                if (!string.IsNullOrEmpty(key))
                    accountMap.TryAdd(key, (a.Id, a.AccountNameAr, a.IsSummary, a.IsActive));
            }

            var allCostCenters = await _context.CostCenters
                .AsNoTracking()
                .Select(c => new { c.Id, c.Code, c.NameAr, c.IsActive, c.ParentId })
                .ToListAsync(cancellationToken);

            var parentCcIds = allCostCenters
                .Where(c => c.ParentId.HasValue)
                .Select(c => c.ParentId!.Value)
                .ToHashSet();

            var costCenterMap = new Dictionary<string, (int Id, string NameAr, bool IsActive, bool IsParent)>(allCostCenters.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var c in allCostCenters)
            {
                var key = c.Code.Trim();
                if (!string.IsNullOrEmpty(key))
                    costCenterMap.TryAdd(key, (c.Id, c.NameAr, c.IsActive, parentCcIds.Contains(c.Id)));
            }

            var customers = await _context.Customers
                .AsNoTracking()
                .Select(c => new { c.Id, c.Code, c.NameAr, c.IsActive })
                .ToListAsync(cancellationToken);

            var customerMap = new Dictionary<string, (int Id, string NameAr, bool IsActive)>(customers.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var c in customers)
            {
                var key = c.Code.Trim();
                if (!string.IsNullOrEmpty(key))
                    customerMap.TryAdd(key, (c.Id, c.NameAr, c.IsActive));
            }

            var vendors = await _context.Vendors
                .AsNoTracking()
                .Select(v => new { v.Id, v.Code, v.NameAr, v.IsActive })
                .ToListAsync(cancellationToken);

            var vendorMap = new Dictionary<string, (int Id, string NameAr, bool IsActive)>(vendors.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var v in vendors)
            {
                var key = v.Code.Trim();
                if (!string.IsNullOrEmpty(key))
                    vendorMap.TryAdd(key, (v.Id, v.NameAr, v.IsActive));
            }

            var currencies = await _context.Currencies
                .AsNoTracking()
                .Select(c => new { c.Id, c.Code, c.ExchangeRate, c.IsBaseCurrency, c.IsActive })
                .ToListAsync(cancellationToken);

            var baseCurrency = currencies.FirstOrDefault(c => c.IsBaseCurrency);
            var currencyMap = new Dictionary<string, (int Id, decimal ExchangeRate, bool IsBaseCurrency, bool IsActive)>(currencies.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var c in currencies)
            {
                var key = c.Code.Trim();
                if (!string.IsNullOrEmpty(key))
                    currencyMap.TryAdd(key, (c.Id, c.ExchangeRate, c.IsBaseCurrency, c.IsActive));
            }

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

            // Fast date -> period resolution cache (avoids scanning periods list for 500k rows)
            var periodCache = new Dictionary<DateTime, (int PeriodId, string? Error)>();
            (int PeriodId, string? Error) ResolvePeriod(DateTime date)
            {
                var d = date.Date;
                if (periodCache.TryGetValue(d, out var cached))
                    return cached;

                var period = periods.FirstOrDefault(p => p.StartDate.Date <= d && p.EndDate.Date >= d);
                (int, string?) resolved;
                if (period == null)
                    resolved = (0, $"لا توجد فترة مالية تغطي التاريخ {d:yyyy/MM/dd}.");
                else if (period.IsClosed || period.YearIsClosed)
                    resolved = (0, $"الفترة المالية ({period.PeriodName}) أو السنة المالية ({period.YearName}) مغلقة.");
                else
                    resolved = (period.Id, null);

                periodCache[d] = resolved;
                return resolved;
            }

            // 2. Stream Excel rows using OpenXmlReader (SAX)
            status.State = "Reading";
            status.PhaseMessage = "جاري قراءة سطور ملف الإكسل (Streaming)...";
            status.ProgressPercent = 5;
            Emit();

            var groups = new Dictionary<string, List<RawRow>>(StringComparer.OrdinalIgnoreCase);
            var groupOrder = new List<string>();
            int totalRowsRead = 0;

            void AddError(string err)
            {
                status.ErrorCount++;
                if (status.Errors.Count < MaxStoredErrors)
                    status.Errors.Add(err);
            }

            using (var doc = SpreadsheetDocument.Open(filePath, false))
            {
                var workbookPart = doc.WorkbookPart
                    ?? throw new InvalidOperationException("ملف الإكسل لا يحتوي على مصنف صالح.");

                // Load SharedStrings once into a flat array for O(1) lookup
                string[] sharedStrings = Array.Empty<string>();
                var sstPart = workbookPart.SharedStringTablePart;
                if (sstPart?.SharedStringTable != null)
                {
                    var items = sstPart.SharedStringTable.Elements<SharedStringItem>();
                    var sstList = new List<string>();
                    foreach (var item in items)
                        sstList.Add(item.InnerText);
                    sharedStrings = sstList.ToArray();
                }

                var firstSheet = workbookPart.Workbook.Descendants<Sheet>().FirstOrDefault()
                    ?? throw new InvalidOperationException("ملف الإكسل لا يحتوي على أي ورقة عمل.");

                var worksheetPart = (WorksheetPart)workbookPart.GetPartById(firstSheet.Id!.Value!);

                using var reader = OpenXmlReader.Create(worksheetPart);
                var rowValues = new string?[13];

                while (reader.Read())
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (reader.ElementType != typeof(Row) || !reader.IsStartElement)
                        continue;

                    var rowElement = (Row)reader.LoadCurrentElement()!;
                    var rowNum = (int)(rowElement.RowIndex?.Value ?? 0);
                    if (rowNum <= 1) continue; // Skip header row

                    Array.Clear(rowValues, 0, rowValues.Length);
                    bool hasAnyValue = false;

                    foreach (var cell in rowElement.Elements<Cell>())
                    {
                        var colIdx = GetColumnIndex(cell.CellReference?.Value);
                        if (colIdx < 1 || colIdx > 13) continue;

                        var text = ReadCellValue(cell, sharedStrings);
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            rowValues[colIdx - 1] = text.Trim();
                            hasAnyValue = true;
                        }
                    }

                    if (!hasAnyValue) continue;

                    totalRowsRead++;

                    var groupKey = rowValues[0];
                    if (string.IsNullOrWhiteSpace(groupKey))
                    {
                        AddError($"السطر {rowNum}: رقم المجموعة / القيد مطلوب لربط سطور القيد معاً.");
                        continue;
                    }

                    var raw = new RawRow
                    {
                        RowNumber = rowNum,
                        RawDate = rowValues[1],
                        EntryDescription = rowValues[2],
                        Reference = rowValues[3],
                        CurrencyCode = rowValues[4],
                        RawExchangeRate = rowValues[5],
                        AccountCode = rowValues[6],
                        RawDebit = rowValues[7],
                        RawCredit = rowValues[8],
                        LineDescription = rowValues[9],
                        CostCenterCode = rowValues[10],
                        CustomerCode = rowValues[11],
                        VendorCode = rowValues[12]
                    };

                    if (!groups.TryGetValue(groupKey, out var list))
                    {
                        list = new List<RawRow>(4);
                        groups[groupKey] = list;
                        groupOrder.Add(groupKey);
                    }
                    list.Add(raw);

                    if (totalRowsRead % 10_000 == 0)
                    {
                        status.RowsRead = totalRowsRead;
                        status.TotalGroups = groupOrder.Count;
                        status.ProgressPercent = Math.Min(40, 5 + (int)(totalRowsRead / 15_000.0));
                        status.PhaseMessage = $"جاري قراءة ملف الإكسل... ({totalRowsRead:N0} سطر | {groupOrder.Count:N0} قيد)";
                        Emit();
                    }
                }
            }

            status.RowsRead = totalRowsRead;
            status.TotalGroups = groupOrder.Count;

            if (totalRowsRead == 0)
            {
                status.State = "Failed";
                status.IsCompleted = true;
                status.Success = false;
                status.PhaseMessage = "الملف فارغ أو لا يحتوي على سطور بيانات صالحة.";
                AddError(status.PhaseMessage);
                Emit();
                return status;
            }

            // 3. Validate all groups in memory & build JournalEntry entities
            status.State = "Validating";
            status.ProgressPercent = 45;
            status.PhaseMessage = $"جاري التحقق من التوازن والحسابات لـ {groupOrder.Count:N0} قيد...";
            Emit();

            // Reserve starting entry number sequence
            var startingMaxNum = await GetCurrentMaxJournalEntryNumberAsync(cancellationToken);
            var entriesToInsert = new List<JournalEntry>(groupOrder.Count);
            var nowUtc = DateTime.UtcNow;
            int processedGroups = 0;

            foreach (var groupKey in groupOrder)
            {
                cancellationToken.ThrowIfCancellationRequested();
                processedGroups++;

                var rawLines = groups[groupKey];
                bool groupValid = true;

                void GroupError(string msg)
                {
                    groupValid = false;
                    AddError($"القيد '{groupKey}': {msg}");
                }

                if (rawLines.Count < 2)
                {
                    GroupError("يجب أن يحتوي القيد على سطرين على الأقل.");
                }

                // Resolve header fields with inheritance from first non-empty row in the group
                DateTime? entryDate = null;
                bool dateMismatch = false;
                string? description = null;
                string? reference = null;
                string? currencyCode = null;
                bool currencyMismatch = false;
                decimal? requestedRate = null;

                foreach (var r in rawLines)
                {
                    if (!string.IsNullOrWhiteSpace(r.RawDate))
                    {
                        if (TryParseExcelDate(r.RawDate, out var parsedDate))
                        {
                            if (!entryDate.HasValue)
                                entryDate = parsedDate;
                            else if (entryDate.Value != parsedDate)
                                dateMismatch = true;
                        }
                        else
                        {
                            GroupError($"صيغة التاريخ '{r.RawDate}' في السطر {r.RowNumber} غير صالحة.");
                        }
                    }

                    if (description == null && !string.IsNullOrWhiteSpace(r.EntryDescription))
                        description = r.EntryDescription;

                    if (reference == null && !string.IsNullOrWhiteSpace(r.Reference))
                        reference = r.Reference;

                    if (!string.IsNullOrWhiteSpace(r.CurrencyCode))
                    {
                        if (currencyCode == null)
                            currencyCode = r.CurrencyCode;
                        else if (!string.Equals(currencyCode, r.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                            currencyMismatch = true;
                    }

                    if (!requestedRate.HasValue && !string.IsNullOrWhiteSpace(r.RawExchangeRate))
                    {
                        if (TryParseDecimal(r.RawExchangeRate, out var rateVal))
                        {
                            if (rateVal <= 0)
                                GroupError($"سعر الصرف في السطر {r.RowNumber} يجب أن يكون أكبر من صفر.");
                            else
                                requestedRate = rateVal;
                        }
                        else
                        {
                            GroupError($"قيمة سعر الصرف '{r.RawExchangeRate}' في السطر {r.RowNumber} غير صالحة.");
                        }
                    }
                }

                int fiscalPeriodId = 0;
                if (!entryDate.HasValue)
                {
                    GroupError("تاريخ القيد مطلوب.");
                }
                else if (dateMismatch)
                {
                    GroupError("تواريخ السطور غير متطابقة داخل نفس القيد.");
                }
                else
                {
                    var (pid, pErr) = ResolvePeriod(entryDate.Value);
                    if (pErr != null) GroupError(pErr);
                    else fiscalPeriodId = pid;
                }

                if (string.IsNullOrWhiteSpace(description))
                {
                    GroupError("البيان العام للقيد مطلوب.");
                }

                int currencyId = 0;
                decimal exchangeRate = 1m;
                if (currencyMismatch)
                {
                    GroupError("لا يمكن استخدام أكثر من عملة داخل نفس القيد.");
                }
                else if (string.IsNullOrWhiteSpace(currencyCode))
                {
                    if (baseCurrency == null)
                        GroupError("لا توجد عملة أساسية في النظام.");
                    else
                    {
                        currencyId = baseCurrency.Id;
                        exchangeRate = baseCurrency.ExchangeRate > 0 ? baseCurrency.ExchangeRate : 1m;
                    }
                }
                else
                {
                    if (!currencyMap.TryGetValue(currencyCode, out var curr))
                        GroupError($"رمز العملة '{currencyCode}' غير موجود.");
                    else if (!curr.IsActive)
                        GroupError($"العملة '{currencyCode}' غير نشطة.");
                    else
                    {
                        currencyId = curr.Id;
                        exchangeRate = curr.IsBaseCurrency
                            ? 1m
                            : (requestedRate.HasValue && requestedRate.Value > 0 ? requestedRate.Value : curr.ExchangeRate);
                        if (exchangeRate <= 0)
                            GroupError("سعر الصرف يجب أن يكون أكبر من صفر.");
                    }
                }

                // Validate lines
                var lineInputs = new List<JournalEntryLineInput>(rawLines.Count);
                decimal totalDebit = 0m;
                decimal totalCredit = 0m;

                foreach (var r in rawLines)
                {
                    decimal debit = 0m;
                    decimal credit = 0m;

                    if (!string.IsNullOrWhiteSpace(r.RawDebit) && !TryParseDecimal(r.RawDebit, out debit))
                        GroupError($"قيمة المدين '{r.RawDebit}' في السطر {r.RowNumber} غير صالحة.");
                    if (!string.IsNullOrWhiteSpace(r.RawCredit) && !TryParseDecimal(r.RawCredit, out credit))
                        GroupError($"قيمة الدائن '{r.RawCredit}' في السطر {r.RowNumber} غير صالحة.");

                    if (debit < 0 || credit < 0)
                        GroupError($"السطر {r.RowNumber}: لا يمكن إدخال مبالغ سالبة.");
                    else if (debit > 0 && credit > 0)
                        GroupError($"السطر {r.RowNumber}: يجب أن يكون السطر مدين أو دائن فقط.");
                    else if (debit == 0 && credit == 0)
                        GroupError($"السطر {r.RowNumber}: يجب إدخال مبلغ مدين أو دائن أكبر من صفر.");

                    int accountId = 0;
                    if (string.IsNullOrWhiteSpace(r.AccountCode))
                    {
                        GroupError($"السطر {r.RowNumber}: رمز الحساب مطلوب.");
                    }
                    else if (!accountMap.TryGetValue(r.AccountCode, out var acc))
                    {
                        GroupError($"السطر {r.RowNumber}: الحساب '{r.AccountCode}' غير موجود.");
                    }
                    else
                    {
                        if (acc.IsSummary) GroupError($"السطر {r.RowNumber}: لا يمكن الترحيل على حساب تجميعي ({acc.NameAr}).");
                        if (!acc.IsActive) GroupError($"السطر {r.RowNumber}: الحساب '{acc.NameAr}' غير نشط.");
                        accountId = acc.Id;
                    }

                    int? costCenterId = null;
                    if (!string.IsNullOrWhiteSpace(r.CostCenterCode))
                    {
                        if (!costCenterMap.TryGetValue(r.CostCenterCode, out var cc))
                            GroupError($"السطر {r.RowNumber}: مركز التكلفة '{r.CostCenterCode}' غير موجود.");
                        else
                        {
                            if (!cc.IsActive) GroupError($"السطر {r.RowNumber}: مركز التكلفة '{cc.NameAr}' غير نشط.");
                            if (cc.IsParent) GroupError($"السطر {r.RowNumber}: لا يمكن الترحيل على مركز تكلفة رئيسي ({cc.NameAr}).");
                            costCenterId = cc.Id;
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(r.CustomerCode) && !string.IsNullOrWhiteSpace(r.VendorCode))
                    {
                        GroupError($"السطر {r.RowNumber}: لا يمكن ربط السطر بعميل ومورد معاً.");
                    }

                    int? customerId = null;
                    if (!string.IsNullOrWhiteSpace(r.CustomerCode))
                    {
                        if (!customerMap.TryGetValue(r.CustomerCode, out var cust))
                            GroupError($"السطر {r.RowNumber}: العميل '{r.CustomerCode}' غير موجود.");
                        else if (!cust.IsActive)
                            GroupError($"السطر {r.RowNumber}: العميل '{cust.NameAr}' غير نشط.");
                        else
                            customerId = cust.Id;
                    }

                    int? vendorId = null;
                    if (!string.IsNullOrWhiteSpace(r.VendorCode))
                    {
                        if (!vendorMap.TryGetValue(r.VendorCode, out var vend))
                            GroupError($"السطر {r.RowNumber}: المورد '{r.VendorCode}' غير موجود.");
                        else if (!vend.IsActive)
                            GroupError($"السطر {r.RowNumber}: المورد '{vend.NameAr}' غير نشط.");
                        else
                            vendorId = vend.Id;
                    }

                    totalDebit += debit;
                    totalCredit += credit;

                    if (groupValid)
                    {
                        lineInputs.Add(new JournalEntryLineInput
                        {
                            AccountId = accountId,
                            DebitAmount = debit,
                            CreditAmount = credit,
                            Description = Truncate(r.LineDescription, 500),
                            CostCenterId = costCenterId,
                            CustomerId = customerId,
                            VendorId = vendorId
                        });
                    }
                }

                if (totalDebit != totalCredit)
                    GroupError($"القيد غير متوازن (المدين: {totalDebit:N2}، الدائن: {totalCredit:N2}).");
                else if (totalDebit <= 0)
                    GroupError("إجمالي القيد يجب أن يكون أكبر من صفر.");

                if (!groupValid)
                {
                    status.SkippedEntries++;
                    continue;
                }

                startingMaxNum++;
                var entryNumber = $"JE-{startingMaxNum:D6}";

                entriesToInsert.Add(new JournalEntry
                {
                    EntryNumber = entryNumber,
                    EntryDate = entryDate!.Value,
                    Description = Truncate(description!, 500)!,
                    Reference = Truncate(reference, 100),
                    Status = autoPost ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                    PostedAt = autoPost ? nowUtc : null,
                    PostedBy = autoPost ? importedBy : null,
                    FiscalPeriodId = fiscalPeriodId,
                    CurrencyId = currencyId,
                    ExchangeRate = exchangeRate,
                    CreatedBy = importedBy,
                    CreatedAt = nowUtc,
                    Lines = JournalEntryValidationHelper.BuildBalancedLines(lineInputs, exchangeRate, fractionDigits)
                });

                if (processedGroups % 5_000 == 0)
                {
                    status.ValidEntries = entriesToInsert.Count;
                    status.ProgressPercent = 45 + (int)(20.0 * processedGroups / Math.Max(1, groupOrder.Count));
                    status.PhaseMessage = $"جاري التحقق من القيود... ({processedGroups:N0} / {groupOrder.Count:N0})";
                    Emit();
                }
            }

            // Free raw grouped rows immediately to keep memory minimal before bulk copy
            groups.Clear();
            groupOrder.Clear();

            status.ValidEntries = entriesToInsert.Count;

            if (!skipInvalidEntries && status.ErrorCount > 0)
            {
                status.State = "Failed";
                status.IsCompleted = true;
                status.Success = false;
                status.ProgressPercent = 100;
                status.PhaseMessage = $"تم إيقاف الاستيراد لوجود {status.ErrorCount:N0} خطأ في الملف. يرجى تصحيح الأخطاء أو تفعيل خيار تخطي القيود الخاطئة.";
                status.CompletedAtUtc = DateTime.UtcNow;
                await WriteImportLogAsync(originalFileName, importedBy, status, sw.Elapsed.TotalSeconds, cancellationToken);
                Emit();
                return status;
            }

            if (entriesToInsert.Count == 0)
            {
                status.State = "Failed";
                status.IsCompleted = true;
                status.Success = false;
                status.ProgressPercent = 100;
                status.PhaseMessage = "لا توجد قيود صالحة للاستيراد.";
                status.CompletedAtUtc = DateTime.UtcNow;
                await WriteImportLogAsync(originalFileName, importedBy, status, sw.Elapsed.TotalSeconds, cancellationToken);
                Emit();
                return status;
            }

            // 4. Bulk insert all validated entries & lines via SqlBulkCopy
            status.State = "Inserting";
            status.ProgressPercent = 65;
            status.PhaseMessage = $"جاري الإدخال السريع لـ {entriesToInsert.Count:N0} قيد في قاعدة البيانات (SqlBulkCopy)...";
            Emit();

            int totalEntriesToInsert = entriesToInsert.Count;
            JournalBulkInsertResult bulkResult;

            if (_bulkInserter != null)
            {
                bulkResult = await _bulkInserter.BulkInsertAsync(
                    entriesToInsert,
                    (insertedEntries, insertedLines) =>
                    {
                        status.EntriesInserted = insertedEntries;
                        status.LinesInserted = insertedLines;
                        status.ProgressPercent = 65 + (int)(33.0 * insertedEntries / Math.Max(1, totalEntriesToInsert));
                        status.PhaseMessage = $"تم إدخال {insertedEntries:N0} قيد ({insertedLines:N0} سطر)...";
                        Emit();
                    },
                    cancellationToken);
            }
            else
            {
                // Fallback for tests without DI-registered IJournalEntryBulkInserter
                bulkResult = await FallbackChunkedEfInsertAsync(entriesToInsert, cancellationToken);
            }

            if (autoPost)
            {
                await ApplyPartyBalancesForAutoPostedAsync(entriesToInsert, nowUtc, cancellationToken);
            }

            status.EntriesInserted = bulkResult.EntriesInserted;
            status.LinesInserted = bulkResult.LinesInserted;
            status.ProgressPercent = 100;
            status.State = "Completed";
            status.IsCompleted = true;
            status.Success = true;
            status.CompletedAtUtc = DateTime.UtcNow;
            var statusLabel = autoPost ? "مرحّل" : "مسودة";
            status.PhaseMessage = $"اكتمل الاستيراد بنجاح ({statusLabel}): تم حفظ {status.EntriesInserted:N0} قيد ({status.LinesInserted:N0} سطر) في {sw.Elapsed.TotalSeconds:F1} ثانية.";

            await WriteImportLogAsync(originalFileName, importedBy, status, sw.Elapsed.TotalSeconds, cancellationToken);
            Emit();
            return status;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[JournalEntries] فشل الاستيراد السريع للملف {FileName}", originalFileName);
            status.State = "Failed";
            status.IsCompleted = true;
            status.Success = false;
            status.CompletedAtUtc = DateTime.UtcNow;
            status.PhaseMessage = $"حدث خطأ أثناء الاستيراد: {ex.Message}";
            status.ErrorCount++;
            if (status.Errors.Count < MaxStoredErrors)
                status.Errors.Add(ex.Message);
            Emit();
            return status;
        }
    }

    private async Task ApplyPartyBalancesForAutoPostedAsync(
        IReadOnlyList<JournalEntry> entries,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var balanceSource = await PartyBalanceService.GetBalanceSourceAsync(_context, cancellationToken);
        if (balanceSource != PartyBalanceSource.StoredLedger)
            return;

        var customerIds = entries
            .SelectMany(e => e.Lines)
            .Where(l => l.CustomerId.HasValue)
            .Select(l => l.CustomerId!.Value)
            .Distinct()
            .ToList();

        var vendorIds = entries
            .SelectMany(e => e.Lines)
            .Where(l => l.VendorId.HasValue)
            .Select(l => l.VendorId!.Value)
            .Distinct()
            .ToList();

        if (!customerIds.Any() && !vendorIds.Any())
            return;

        var customers = customerIds.Any()
            ? await _context.Customers.Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken)
            : new Dictionary<int, Customer>();

        var vendors = vendorIds.Any()
            ? await _context.Vendors.Where(v => vendorIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, cancellationToken)
            : new Dictionary<int, Vendor>();

        foreach (var entry in entries)
        {
            foreach (var line in entry.Lines)
            {
                if (line.CustomerId.HasValue && customers.TryGetValue(line.CustomerId.Value, out var customer))
                {
                    decimal debit = line.BaseDebitAmount != 0 ? line.BaseDebitAmount : line.DebitAmount;
                    decimal credit = line.BaseCreditAmount != 0 ? line.BaseCreditAmount : line.CreditAmount;
                    customer.Balance += (debit - credit);
                    customer.UpdatedAt = nowUtc;

                    _context.CustomerLedgers.Add(new Domain.Sales.Entities.CustomerLedger
                    {
                        CustomerId = customer.Id,
                        TransactionDate = entry.EntryDate,
                        TransactionType = "JournalEntry",
                        ReferenceNumber = entry.EntryNumber,
                        ReferenceId = entry.Id,
                        Debit = debit,
                        Credit = credit,
                        RunningBalance = customer.Balance,
                        Notes = string.IsNullOrWhiteSpace(line.Description) ? entry.Description : line.Description,
                        CreatedAt = nowUtc
                    });
                }

                if (line.VendorId.HasValue && vendors.TryGetValue(line.VendorId.Value, out var vendor))
                {
                    decimal debit = line.BaseDebitAmount != 0 ? line.BaseDebitAmount : line.DebitAmount;
                    decimal credit = line.BaseCreditAmount != 0 ? line.BaseCreditAmount : line.CreditAmount;
                    vendor.Balance += (credit - debit);
                    vendor.UpdatedAt = nowUtc;

                    _context.VendorLedgers.Add(new VendorLedger
                    {
                        VendorId = vendor.Id,
                        TransactionDate = entry.EntryDate,
                        TransactionType = "JournalEntry",
                        ReferenceNumber = entry.EntryNumber,
                        ReferenceId = entry.Id,
                        Debit = debit,
                        Credit = credit,
                        RunningBalance = vendor.Balance,
                        Notes = string.IsNullOrWhiteSpace(line.Description) ? entry.Description : line.Description,
                        CreatedAt = nowUtc
                    });
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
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

    private async Task<JournalBulkInsertResult> FallbackChunkedEfInsertAsync(
        IReadOnlyList<JournalEntry> entries,
        CancellationToken cancellationToken)
    {
        int entriesCount = 0;
        int linesCount = 0;
        const int chunkSize = 2000;

        for (int i = 0; i < entries.Count; i += chunkSize)
        {
            var chunk = entries.Skip(i).Take(chunkSize).ToList();
            _context.JournalEntries.AddRange(chunk);
            await _context.SaveChangesAsync(cancellationToken);
            entriesCount += chunk.Count;
            linesCount += chunk.Sum(e => e.Lines.Count);
        }

        return new JournalBulkInsertResult
        {
            EntriesInserted = entriesCount,
            LinesInserted = linesCount
        };
    }

    private async Task WriteImportLogAsync(
        string fileName,
        string importedBy,
        JournalImportJobStatusDto status,
        double durationSeconds,
        CancellationToken cancellationToken)
    {
        try
        {
            var log = new Domain.Common.Entities.ExcelImportLog
            {
                ModuleName = "JournalEntries",
                FileName = fileName,
                TotalRows = status.RowsRead,
                ImportedCount = status.EntriesInserted,
                UpdatedCount = 0,
                FailedCount = status.SkippedEntries,
                ErrorsSummary = status.Errors.Any() ? JsonSerializer.Serialize(status.Errors.Take(50)) : null,
                ImportedBy = importedBy,
                ImportedAt = DateTime.UtcNow,
                DurationSeconds = durationSeconds,
                Success = status.Success
            };
            _context.ExcelImportLogs.Add(log);
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[JournalEntries] فشل حفظ سجل الاستيراد");
        }
    }

    private static string ReadCellValue(Cell cell, string[] sharedStrings)
    {
        var dt = cell.DataType?.Value;
        if (dt == CellValues.SharedString)
        {
            if (int.TryParse(cell.CellValue?.Text, out int idx) && idx >= 0 && idx < sharedStrings.Length)
                return sharedStrings[idx];
            return string.Empty;
        }
        if (dt == CellValues.InlineString)
        {
            return cell.InlineString?.InnerText ?? cell.InnerText;
        }
        return cell.CellValue?.Text ?? string.Empty;
    }

    private static int GetColumnIndex(string? cellReference)
    {
        if (string.IsNullOrEmpty(cellReference)) return 0;
        int col = 0;
        foreach (char ch in cellReference)
        {
            if (char.IsLetter(ch))
                col = col * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            else
                break;
        }
        return col;
    }

    private static bool TryParseExcelDate(string raw, out DateTime date)
    {
        // Numeric Excel OADate (e.g. 46023)
        if (double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var oa) && oa >= 1 && oa < 2958466)
        {
            try
            {
                date = DateTime.FromOADate(oa).Date;
                return true;
            }
            catch
            {
                // Fall through to string parsing
            }
        }

        string[] formats = { "yyyy-MM-dd", "yyyy/MM/dd", "dd/MM/yyyy", "dd-MM-yyyy", "M/d/yyyy", "yyyy-MM-ddTHH:mm:ss" };
        if (DateTime.TryParseExact(raw, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ||
            DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed) ||
            DateTime.TryParse(raw, CultureInfo.CurrentCulture, DateTimeStyles.None, out parsed))
        {
            date = parsed.Date;
            return true;
        }

        date = default;
        return false;
    }

    private static bool TryParseDecimal(string raw, out decimal value) =>
        decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out value) ||
        decimal.TryParse(raw, NumberStyles.Any, CultureInfo.CurrentCulture, out value);

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private sealed class RawRow
    {
        public int RowNumber;
        public string? RawDate;
        public string? EntryDescription;
        public string? Reference;
        public string? CurrencyCode;
        public string? RawExchangeRate;
        public string? AccountCode;
        public string? RawDebit;
        public string? RawCredit;
        public string? LineDescription;
        public string? CostCenterCode;
        public string? CustomerCode;
        public string? VendorCode;
    }
}
