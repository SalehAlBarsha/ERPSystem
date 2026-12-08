using ClosedXML.Excel;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace ERPSystem.Application.Accounting.FiscalYears.Commands;

public class ParsedOpeningBalanceDto : ParsedDtoBase
{
    public string AccountCode { get; set; } = string.Empty;
    public int? AccountId { get; set; }
    public string? AccountNameAr { get; set; }
    public decimal DebitBalance { get; set; }
    public decimal CreditBalance { get; set; }
    public string? CostCenterCode { get; set; }
    public int? CostCenterId { get; set; }
    public string? CustomerCode { get; set; }
    public int? CustomerId { get; set; }
    public string? VendorCode { get; set; }
    public int? VendorId { get; set; }
    public string? Notes { get; set; }
}

public class ParseOpeningBalancesExcelCommand : IRequest<List<ParsedOpeningBalanceDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseOpeningBalancesExcelCommandHandler : IRequestHandler<ParseOpeningBalancesExcelCommand, List<ParsedOpeningBalanceDto>>
{
    private readonly OpeningBalancesExcelParser _parser;

    public ParseOpeningBalancesExcelCommandHandler(OpeningBalancesExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedOpeningBalanceDto>> Handle(ParseOpeningBalancesExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
            throw new InvalidOperationException(result.GlobalError);

        return result.Items;
    }
}

public class OpeningBalancesExcelParser : ExcelParserBase<ParsedOpeningBalanceDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, (int Id, string NameAr, bool IsSummary, bool IsActive)> _dbAccounts = new();
    private Dictionary<string, (int Id, bool IsActive, bool IsParent)> _dbCostCenters = new();
    private Dictionary<string, (int Id, bool IsActive)> _dbCustomers = new();
    private Dictionary<string, (int Id, bool IsActive)> _dbVendors = new();

    public OpeningBalancesExcelParser(IERPDbContext context, ILogger<OpeningBalancesExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        _dbAccounts = await _context.Accounts
            .AsNoTracking()
            .ToDictionaryAsync(
                a => a.AccountCode.Trim().ToLower(),
                a => (a.Id, a.AccountNameAr, a.IsSummary, a.IsActive),
                cancellationToken);

        var allCC = await _context.CostCenters
            .AsNoTracking()
            .Select(c => new { c.Id, c.Code, c.IsActive, c.ParentId })
            .ToListAsync(cancellationToken);
        var parentIds = allCC.Where(c => c.ParentId.HasValue).Select(c => c.ParentId!.Value).ToHashSet();
        _dbCostCenters = allCC.ToDictionary(c => c.Code.Trim().ToLower(), c => (c.Id, c.IsActive, parentIds.Contains(c.Id)));

        _dbCustomers = await _context.Customers
            .AsNoTracking()
            .ToDictionaryAsync(c => c.Code.Trim().ToLower(), c => (c.Id, c.IsActive), cancellationToken);

        _dbVendors = await _context.Vendors
            .AsNoTracking()
            .ToDictionaryAsync(v => v.Code.Trim().ToLower(), v => (v.Id, v.IsActive), cancellationToken);
    }

    protected override ParsedOpeningBalanceDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedOpeningBalanceDto();
        dto.AccountCode = row.Cell(1).GetString().Trim();

        var debitStr = row.Cell(2).GetString().Trim();
        if (!string.IsNullOrWhiteSpace(debitStr))
        {
            if (decimal.TryParse(debitStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ||
                decimal.TryParse(debitStr, NumberStyles.Any, CultureInfo.CurrentCulture, out d))
                dto.DebitBalance = d;
            else
                dto.AddError($"قيمة المدين '{debitStr}' غير صالحة.");
        }

        var creditStr = row.Cell(3).GetString().Trim();
        if (!string.IsNullOrWhiteSpace(creditStr))
        {
            if (decimal.TryParse(creditStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var c) ||
                decimal.TryParse(creditStr, NumberStyles.Any, CultureInfo.CurrentCulture, out c))
                dto.CreditBalance = c;
            else
                dto.AddError($"قيمة الدائن '{creditStr}' غير صالحة.");
        }

        dto.CostCenterCode = NullIfEmpty(row.Cell(4).GetString());
        dto.CustomerCode = NullIfEmpty(row.Cell(5).GetString());
        dto.VendorCode = NullIfEmpty(row.Cell(6).GetString());
        dto.Notes = NullIfEmpty(row.Cell(7).GetString());

        return dto;
    }

    protected override void ValidateRow(ParsedOpeningBalanceDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrWhiteSpace(dto.AccountCode))
        {
            dto.AddError("رمز الحساب مطلوب.");
        }
        else
        {
            var normAcc = dto.AccountCode.Trim().ToLower();
            if (!_dbAccounts.TryGetValue(normAcc, out var acc))
                dto.AddError($"الحساب '{dto.AccountCode}' غير موجود في دليل الحسابات.");
            else
            {
                dto.AccountId = acc.Id;
                dto.AccountNameAr = acc.NameAr;
                if (acc.IsSummary || !acc.IsActive)
                    dto.AddError($"الحساب '{dto.AccountCode}' يجب أن يكون حساباً فرعياً نشطاً.");
            }
        }

        if (dto.DebitBalance < 0 || dto.CreditBalance < 0)
            dto.AddError("لا يمكن إدخال مبالغ سالبة.");
        else if (dto.DebitBalance > 0 && dto.CreditBalance > 0)
            dto.AddError("كل سطر يجب أن يحتوي على رصيد مدين أو دائن فقط.");
        else if (dto.DebitBalance == 0 && dto.CreditBalance == 0)
            dto.AddError("يجب إدخال قيمة مدينة أو دائنة أكبر من صفر.");

        if (!string.IsNullOrWhiteSpace(dto.CostCenterCode))
        {
            var normCC = dto.CostCenterCode.Trim().ToLower();
            if (!_dbCostCenters.TryGetValue(normCC, out var cc))
                dto.AddError($"مركز التكلفة '{dto.CostCenterCode}' غير موجود.");
            else if (!cc.IsActive || cc.IsParent)
                dto.AddError($"مركز التكلفة '{dto.CostCenterCode}' يجب أن يكون مركزاً فرعياً نشطاً.");
            else
                dto.CostCenterId = cc.Id;
        }

        if (!string.IsNullOrWhiteSpace(dto.CustomerCode) && !string.IsNullOrWhiteSpace(dto.VendorCode))
            dto.AddError("لا يمكن ربط السطر بعميل ومورد في نفس الوقت.");

        if (!string.IsNullOrWhiteSpace(dto.CustomerCode))
        {
            var normC = dto.CustomerCode.Trim().ToLower();
            if (!_dbCustomers.TryGetValue(normC, out var c))
                dto.AddError($"العميل '{dto.CustomerCode}' غير موجود.");
            else if (!c.IsActive)
                dto.AddError($"العميل '{dto.CustomerCode}' غير نشط.");
            else
                dto.CustomerId = c.Id;
        }

        if (!string.IsNullOrWhiteSpace(dto.VendorCode))
        {
            var normV = dto.VendorCode.Trim().ToLower();
            if (!_dbVendors.TryGetValue(normV, out var v))
                dto.AddError($"المورد '{dto.VendorCode}' غير موجود.");
            else if (!v.IsActive)
                dto.AddError($"المورد '{dto.VendorCode}' غير نشط.");
            else
                dto.VendorId = v.Id;
        }
    }

    // Multiple opening balance rows may share the same account (e.g., split by CostCenter/Customer/Vendor)
    protected override string? GetRowKey(ParsedOpeningBalanceDto dto) => null;

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
