using ClosedXML.Excel;
using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class ParseJournalEntriesExcelCommand : IRequest<List<ParsedJournalEntryLineDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseJournalEntriesExcelCommandHandler : IRequestHandler<ParseJournalEntriesExcelCommand, List<ParsedJournalEntryLineDto>>
{
    private readonly JournalEntriesExcelParser _parser;

    public ParseJournalEntriesExcelCommandHandler(JournalEntriesExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedJournalEntryLineDto>> Handle(ParseJournalEntriesExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAndValidateEntriesAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class JournalEntriesExcelParser : ExcelParserBase<ParsedJournalEntryLineDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, (int Id, string NameAr, bool IsSummary, bool IsActive)> _dbAccounts = new();
    private Dictionary<string, (int Id, string NameAr, bool IsActive, bool IsParent)> _dbCostCenters = new();
    private Dictionary<string, (int Id, string NameAr, bool IsActive)> _dbCustomers = new();
    private Dictionary<string, (int Id, string NameAr, bool IsActive)> _dbVendors = new();
    private Dictionary<string, (int Id, decimal ExchangeRate, bool IsBaseCurrency, bool IsActive)> _dbCurrencies = new();
    private List<(DateTime StartDate, DateTime EndDate, bool IsClosed, string PeriodName, bool YearIsClosed, string YearName)> _dbPeriods = new();
    private bool _hasBaseCurrency;

    public JournalEntriesExcelParser(IERPDbContext context, ILogger<JournalEntriesExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    public async Task<ExcelParseResult<ParsedJournalEntryLineDto>> ParseAndValidateEntriesAsync(
        byte[] fileContent,
        string fileName,
        CancellationToken cancellationToken)
    {
        var result = await ParseAsync(fileContent, fileName, cancellationToken);
        if (!result.IsSuccess || !result.Items.Any())
            return result;

        // Cross-row (per-entry group) validation & header inheritance
        var groups = result.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.GroupKey))
            .GroupBy(i => i.GroupKey.Trim(), StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            var lines = group.ToList();
            var groupKey = group.Key;

            // Inherit header values from the first line in the group that defines them
            var firstDate = lines.FirstOrDefault(l => l.EntryDate.HasValue)?.EntryDate;
            var firstDesc = lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.EntryDescription))?.EntryDescription;
            var firstRef = lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.Reference))?.Reference;
            var firstCurr = lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.CurrencyCode))?.CurrencyCode;
            var firstRate = lines.FirstOrDefault(l => l.ExchangeRate.HasValue)?.ExchangeRate;

            foreach (var line in lines)
            {
                if (!line.EntryDate.HasValue && firstDate.HasValue)
                    line.EntryDate = firstDate;
                if (string.IsNullOrWhiteSpace(line.EntryDescription) && !string.IsNullOrWhiteSpace(firstDesc))
                    line.EntryDescription = firstDesc;
                if (string.IsNullOrWhiteSpace(line.Reference) && !string.IsNullOrWhiteSpace(firstRef))
                    line.Reference = firstRef;
                if (string.IsNullOrWhiteSpace(line.CurrencyCode) && !string.IsNullOrWhiteSpace(firstCurr))
                    line.CurrencyCode = firstCurr;
                if (!line.ExchangeRate.HasValue && firstRate.HasValue)
                    line.ExchangeRate = firstRate;
            }

            // Validate header consistency within the group
            if (!firstDate.HasValue)
            {
                foreach (var line in lines)
                    line.AddError($"تاريخ القيد مطلوب للمجموعة '{groupKey}'.");
            }
            else
            {
                var distinctDates = lines.Where(l => l.EntryDate.HasValue).Select(l => l.EntryDate!.Value.Date).Distinct().ToList();
                if (distinctDates.Count > 1)
                {
                    foreach (var line in lines)
                        line.AddError($"تواريخ السطور غير متطابقة داخل القيد '{groupKey}'.");
                }
                else
                {
                    var dateOnly = distinctDates[0];
                    var period = _dbPeriods.FirstOrDefault(p => p.StartDate.Date <= dateOnly && p.EndDate.Date >= dateOnly);
                    if (period.StartDate == default)
                    {
                        foreach (var line in lines)
                            line.AddError($"لا توجد فترة مالية تغطي التاريخ {dateOnly:yyyy/MM/dd}.");
                    }
                    else if (period.IsClosed || period.YearIsClosed)
                    {
                        foreach (var line in lines)
                            line.AddError($"الفترة المالية ({period.PeriodName}) أو السنة المالية ({period.YearName}) مغلقة.");
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(firstDesc))
            {
                foreach (var line in lines)
                    line.AddError($"البيان العام للقيد مطلوب للمجموعة '{groupKey}'.");
            }

            var distinctCurrencies = lines
                .Where(l => !string.IsNullOrWhiteSpace(l.CurrencyCode))
                .Select(l => l.CurrencyCode!.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();
            if (distinctCurrencies.Count > 1)
            {
                foreach (var line in lines)
                    line.AddError($"لا يمكن استخدام أكثر من عملة داخل نفس القيد '{groupKey}'.");
            }
            else if (distinctCurrencies.Count == 0 && !_hasBaseCurrency)
            {
                foreach (var line in lines)
                    line.AddError("لا توجد عملة أساسية في النظام. يرجى تحديد رمز العملة أو إعداد عملة أساسية.");
            }

            if (lines.Count < 2)
            {
                foreach (var line in lines)
                    line.AddError($"القيد '{groupKey}' يجب أن يحتوي على سطرين على الأقل.");
            }

            var totalDebit = lines.Sum(l => l.DebitAmount);
            var totalCredit = lines.Sum(l => l.CreditAmount);
            if (totalDebit != totalCredit)
            {
                foreach (var line in lines)
                    line.AddError($"القيد '{groupKey}' غير متوازن: إجمالي المدين ({totalDebit:N2}) لا يساوي إجمالي الدائن ({totalCredit:N2}).");
            }
            else if (totalDebit <= 0)
            {
                foreach (var line in lines)
                    line.AddError($"إجمالي القيد '{groupKey}' يجب أن يكون أكبر من صفر.");
            }
        }

        return result;
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        _dbAccounts = await _context.Accounts
            .AsNoTracking()
            .ToDictionaryAsync(
                a => a.AccountCode.Trim().ToLower(),
                a => (a.Id, a.AccountNameAr, a.IsSummary, a.IsActive),
                cancellationToken);

        var allCostCenters = await _context.CostCenters
            .AsNoTracking()
            .Select(c => new { c.Id, c.Code, c.NameAr, c.IsActive, c.ParentId })
            .ToListAsync(cancellationToken);

        var parentIds = allCostCenters
            .Where(c => c.ParentId.HasValue)
            .Select(c => c.ParentId!.Value)
            .ToHashSet();

        _dbCostCenters = allCostCenters.ToDictionary(
            c => c.Code.Trim().ToLower(),
            c => (c.Id, c.NameAr, c.IsActive, parentIds.Contains(c.Id)));

        _dbCustomers = await _context.Customers
            .AsNoTracking()
            .ToDictionaryAsync(
                c => c.Code.Trim().ToLower(),
                c => (c.Id, c.NameAr, c.IsActive),
                cancellationToken);

        _dbVendors = await _context.Vendors
            .AsNoTracking()
            .ToDictionaryAsync(
                v => v.Code.Trim().ToLower(),
                v => (v.Id, v.NameAr, v.IsActive),
                cancellationToken);

        var currencies = await _context.Currencies
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        _hasBaseCurrency = currencies.Any(c => c.IsBaseCurrency);
        _dbCurrencies = currencies.ToDictionary(
            c => c.Code.Trim().ToLower(),
            c => (c.Id, c.ExchangeRate, c.IsBaseCurrency, c.IsActive));

        var periods = await _context.FiscalPeriods
            .AsNoTracking()
            .Include(p => p.FiscalYear)
            .Select(p => new
            {
                p.StartDate,
                p.EndDate,
                p.IsClosed,
                p.PeriodName,
                YearIsClosed = p.FiscalYear.IsClosed,
                YearName = p.FiscalYear.YearName
            })
            .ToListAsync(cancellationToken);

        _dbPeriods = periods
            .Select(p => (p.StartDate, p.EndDate, p.IsClosed, p.PeriodName, p.YearIsClosed, p.YearName))
            .ToList();
    }

    protected override ParsedJournalEntryLineDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedJournalEntryLineDto();
        dto.GroupKey = row.Cell(1).GetString().Trim();

        // Parse date (supports native Excel date cells and common string formats)
        var dateCell = row.Cell(2);
        if (!dateCell.IsEmpty())
        {
            if (dateCell.DataType == XLDataType.DateTime)
            {
                dto.EntryDate = dateCell.GetDateTime().Date;
            }
            else if (dateCell.DataType == XLDataType.Number)
            {
                try
                {
                    dto.EntryDate = DateTime.FromOADate(dateCell.GetDouble()).Date;
                }
                catch
                {
                    dto.AddError($"قيمة التاريخ '{dateCell.GetString()}' غير صالحة.");
                }
            }
            else
            {
                var dateStr = dateCell.GetString().Trim();
                if (!string.IsNullOrWhiteSpace(dateStr))
                {
                    string[] formats = { "yyyy-MM-dd", "yyyy/MM/dd", "dd/MM/yyyy", "dd-MM-yyyy", "M/d/yyyy" };
                    if (DateTime.TryParseExact(dateStr, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate) ||
                        DateTime.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDate) ||
                        DateTime.TryParse(dateStr, CultureInfo.CurrentCulture, DateTimeStyles.None, out parsedDate))
                    {
                        dto.EntryDate = parsedDate.Date;
                    }
                    else
                    {
                        dto.AddError($"صيغة التاريخ '{dateStr}' غير صالحة. استخدم الصيغة yyyy-MM-dd.");
                    }
                }
            }
        }

        dto.EntryDescription = row.Cell(3).GetString().Trim();
        dto.Reference = NullIfEmpty(row.Cell(4).GetString());
        dto.CurrencyCode = NullIfEmpty(row.Cell(5).GetString());

        var rateStr = row.Cell(6).GetString().Trim();
        if (!string.IsNullOrWhiteSpace(rateStr))
        {
            if (TryParseDecimal(rateStr, out var rate))
                dto.ExchangeRate = rate;
            else
                dto.AddError($"قيمة سعر الصرف '{rateStr}' غير صالحة.");
        }

        dto.AccountCode = row.Cell(7).GetString().Trim();

        var debitStr = row.Cell(8).GetString().Trim();
        if (!string.IsNullOrWhiteSpace(debitStr))
        {
            if (TryParseDecimal(debitStr, out var debit))
                dto.DebitAmount = debit;
            else
                dto.AddError($"قيمة المدين '{debitStr}' غير صالحة.");
        }

        var creditStr = row.Cell(9).GetString().Trim();
        if (!string.IsNullOrWhiteSpace(creditStr))
        {
            if (TryParseDecimal(creditStr, out var credit))
                dto.CreditAmount = credit;
            else
                dto.AddError($"قيمة الدائن '{creditStr}' غير صالحة.");
        }

        dto.LineDescription = NullIfEmpty(row.Cell(10).GetString());
        dto.CostCenterCode = NullIfEmpty(row.Cell(11).GetString());
        dto.CustomerCode = NullIfEmpty(row.Cell(12).GetString());
        dto.VendorCode = NullIfEmpty(row.Cell(13).GetString());

        return dto;
    }

    protected override void ValidateRow(ParsedJournalEntryLineDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrWhiteSpace(dto.GroupKey))
        {
            dto.AddError("رقم المجموعة / القيد مطلوب لربط سطور القيد معاً.");
        }

        if (dto.ExchangeRate.HasValue && dto.ExchangeRate.Value <= 0)
        {
            dto.AddError("سعر الصرف يجب أن يكون أكبر من صفر.");
        }

        if (!string.IsNullOrWhiteSpace(dto.CurrencyCode))
        {
            var normCurr = dto.CurrencyCode.Trim().ToLower();
            if (!_dbCurrencies.TryGetValue(normCurr, out var curr))
                dto.AddError($"رمز العملة '{dto.CurrencyCode}' غير موجود في النظام.");
            else if (!curr.IsActive)
                dto.AddError($"العملة '{dto.CurrencyCode}' غير نشطة.");
        }

        if (string.IsNullOrWhiteSpace(dto.AccountCode))
        {
            dto.AddError("رمز الحساب مطلوب.");
        }
        else
        {
            var normAcc = dto.AccountCode.Trim().ToLower();
            if (!_dbAccounts.TryGetValue(normAcc, out var acc))
            {
                dto.AddError($"الحساب '{dto.AccountCode}' غير موجود في دليل الحسابات.");
            }
            else
            {
                dto.AccountNameAr = acc.NameAr;
                if (acc.IsSummary)
                    dto.AddError($"لا يمكن الترحيل على حساب تجميعي ({acc.NameAr}).");
                if (!acc.IsActive)
                    dto.AddError($"الحساب '{acc.NameAr}' غير نشط.");
            }
        }

        if (dto.DebitAmount < 0 || dto.CreditAmount < 0)
            dto.AddError("لا يمكن إدخال مبالغ سالبة في سطور القيد.");
        else if (dto.DebitAmount > 0 && dto.CreditAmount > 0)
            dto.AddError("كل سطر يجب أن يكون إما مدين أو دائن وليس الاثنين معاً.");
        else if (dto.DebitAmount == 0 && dto.CreditAmount == 0)
            dto.AddError("كل سطر يجب أن يحتوي على مبلغ مدين أو دائن أكبر من صفر.");

        if (!string.IsNullOrWhiteSpace(dto.CostCenterCode))
        {
            var normCC = dto.CostCenterCode.Trim().ToLower();
            if (!_dbCostCenters.TryGetValue(normCC, out var cc))
            {
                dto.AddError($"مركز التكلفة '{dto.CostCenterCode}' غير موجود.");
            }
            else
            {
                dto.CostCenterNameAr = cc.NameAr;
                if (!cc.IsActive)
                    dto.AddError($"مركز التكلفة '{cc.NameAr}' غير نشط.");
                if (cc.IsParent)
                    dto.AddError($"لا يمكن الترحيل على مركز تكلفة رئيسي ({cc.NameAr}).");
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.CustomerCode) && !string.IsNullOrWhiteSpace(dto.VendorCode))
        {
            dto.AddError("لا يمكن ربط السطر بعميل ومورد في نفس الوقت.");
        }

        if (!string.IsNullOrWhiteSpace(dto.CustomerCode))
        {
            var normCust = dto.CustomerCode.Trim().ToLower();
            if (!_dbCustomers.TryGetValue(normCust, out var cust))
                dto.AddError($"العميل '{dto.CustomerCode}' غير موجود.");
            else
            {
                dto.CustomerNameAr = cust.NameAr;
                if (!cust.IsActive)
                    dto.AddError($"العميل '{cust.NameAr}' غير نشط.");
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.VendorCode))
        {
            var normVend = dto.VendorCode.Trim().ToLower();
            if (!_dbVendors.TryGetValue(normVend, out var vend))
                dto.AddError($"المورد '{dto.VendorCode}' غير موجود.");
            else
            {
                dto.VendorNameAr = vend.NameAr;
                if (!vend.IsActive)
                    dto.AddError($"المورد '{vend.NameAr}' غير نشط.");
            }
        }
    }

    // Multiple rows share the same GroupKey, so do not mark duplicate GroupKey as an error
    protected override string? GetRowKey(ParsedJournalEntryLineDto dto) => null;

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool TryParseDecimal(string raw, out decimal value) =>
        decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out value) ||
        decimal.TryParse(raw, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
}
