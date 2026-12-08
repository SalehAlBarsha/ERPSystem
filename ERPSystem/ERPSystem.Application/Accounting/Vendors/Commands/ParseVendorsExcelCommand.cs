using ClosedXML.Excel;
using ERPSystem.Application.Accounting.Vendors.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Accounting.Vendors.Commands;

public class ParseVendorsExcelCommand : IRequest<List<ParsedVendorDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseVendorsExcelCommandHandler : IRequestHandler<ParseVendorsExcelCommand, List<ParsedVendorDto>>
{
    private readonly VendorsExcelParser _parser;

    public ParseVendorsExcelCommandHandler(VendorsExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedVendorDto>> Handle(ParseVendorsExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class VendorsExcelParser : ExcelParserBase<ParsedVendorDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, VendorLookupDto> _dbVendors = new();
    private Dictionary<string, (int Id, bool IsActive)> _dbCategories = new();
    private Dictionary<string, (int Id, bool IsSummary, bool IsActive)> _dbAccounts = new();

    public VendorsExcelParser(IERPDbContext context, ILogger<VendorsExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    private class VendorLookupDto
    {
        public string NameAr { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? CategoryName { get; set; }
        public string? AccountCode { get; set; }
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        _dbVendors = await _context.Vendors
            .AsNoTracking()
            .Select(v => new
            {
                Key = v.Code.Trim().ToLower(),
                Lookup = new VendorLookupDto
                {
                    NameAr = v.NameAr,
                    Phone = v.Phone,
                    CategoryName = v.Category != null ? v.Category.NameAr : null,
                    AccountCode = v.Account != null ? v.Account.AccountCode : null
                }
            })
            .ToDictionaryAsync(x => x.Key, x => x.Lookup, cancellationToken);

        var categories = await _context.VendorCategories
            .AsNoTracking()
            .Select(c => new { c.Id, c.Code, c.NameAr, c.NameEn, c.IsActive })
            .ToListAsync(cancellationToken);

        _dbCategories = new Dictionary<string, (int Id, bool IsActive)>();
        foreach (var cat in categories)
        {
            if (!string.IsNullOrWhiteSpace(cat.NameAr))
                _dbCategories.TryAdd(cat.NameAr.Trim().ToLower(), (cat.Id, cat.IsActive));
            if (!string.IsNullOrWhiteSpace(cat.NameEn))
                _dbCategories.TryAdd(cat.NameEn.Trim().ToLower(), (cat.Id, cat.IsActive));
            if (!string.IsNullOrWhiteSpace(cat.Code))
                _dbCategories.TryAdd(cat.Code.Trim().ToLower(), (cat.Id, cat.IsActive));
        }

        _dbAccounts = await _context.Accounts
            .AsNoTracking()
            .ToDictionaryAsync(
                a => a.AccountCode.Trim().ToLower(),
                a => (a.Id, a.IsSummary, a.IsActive),
                cancellationToken);
    }

    protected override ParsedVendorDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedVendorDto();
        dto.Code = row.Cell(1).GetString().Trim();
        dto.NameAr = row.Cell(2).GetString().Trim();
        dto.NameEn = row.Cell(3).GetString().Trim();
        dto.Phone = NullIfEmpty(row.Cell(4).GetString());
        dto.Email = NullIfEmpty(row.Cell(5).GetString());
        dto.Address = NullIfEmpty(row.Cell(6).GetString());
        dto.TaxNumber = NullIfEmpty(row.Cell(7).GetString());
        dto.CategoryName = NullIfEmpty(row.Cell(8).GetString());
        dto.AccountCode = NullIfEmpty(row.Cell(9).GetString());

        var isActiveStr = row.Cell(10).GetString().Trim();
        if (string.IsNullOrWhiteSpace(isActiveStr) ||
            isActiveStr.Equals("نعم", StringComparison.OrdinalIgnoreCase) ||
            isActiveStr.Equals("نشط", StringComparison.OrdinalIgnoreCase) ||
            isActiveStr.Equals("true", StringComparison.OrdinalIgnoreCase) ||
            isActiveStr.Equals("1"))
        {
            dto.IsActive = true;
        }
        else if (isActiveStr.Equals("لا", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("غير نشط", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("0"))
        {
            dto.IsActive = false;
        }
        else
        {
            dto.AddError($"قيمة الحالة '{isActiveStr}' غير صالحة. استخدم: نعم أو لا.");
        }

        return dto;
    }

    protected override void ValidateRow(ParsedVendorDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrWhiteSpace(dto.NameAr))
        {
            dto.AddError("اسم المورد (عربي) مطلوب.");
        }

        if (!string.IsNullOrWhiteSpace(dto.Code))
        {
            var normCode = dto.Code.Trim().ToLower();
            if (_dbVendors.TryGetValue(normCode, out var existing))
            {
                dto.IsUpdate = true;
                dto.AddWarning("رمز المورد موجود مسبقاً، سيتم تحديث بياناته.");
                dto.ExistingNameAr = existing.NameAr;
                dto.ExistingPhone = existing.Phone;
                dto.ExistingCategoryName = existing.CategoryName;
                dto.ExistingAccountCode = existing.AccountCode;
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.CategoryName))
        {
            var normCat = dto.CategoryName.Trim().ToLower();
            if (!_dbCategories.TryGetValue(normCat, out var cat))
            {
                dto.AddError($"تصنيف المورد '{dto.CategoryName}' غير موجود في النظام.");
            }
            else if (!cat.IsActive)
            {
                dto.AddError($"تصنيف المورد '{dto.CategoryName}' غير نشط.");
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.AccountCode))
        {
            var normAcc = dto.AccountCode.Trim().ToLower();
            if (!_dbAccounts.TryGetValue(normAcc, out var acc))
            {
                dto.AddError($"الحساب المحاسبي '{dto.AccountCode}' غير موجود في دليل الحسابات.");
            }
            else if (acc.IsSummary || !acc.IsActive)
            {
                dto.AddError($"الحساب المحاسبي '{dto.AccountCode}' يجب أن يكون حساباً فرعياً نشطاً.");
            }
        }
    }

    protected override string? GetRowKey(ParsedVendorDto dto) =>
        string.IsNullOrWhiteSpace(dto.Code) ? null : dto.Code;

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
