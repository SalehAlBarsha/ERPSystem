using ClosedXML.Excel;
using ERPSystem.Application.Accounting.Customers.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace ERPSystem.Application.Accounting.Customers.Commands;

public class ParseCustomersExcelCommand : IRequest<List<ParsedCustomerDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseCustomersExcelCommandHandler : IRequestHandler<ParseCustomersExcelCommand, List<ParsedCustomerDto>>
{
    private readonly CustomersExcelParser _parser;

    public ParseCustomersExcelCommandHandler(CustomersExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedCustomerDto>> Handle(ParseCustomersExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class CustomersExcelParser : ExcelParserBase<ParsedCustomerDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, CustomerLookupDto> _dbCustomers = new();
    private Dictionary<string, (int Id, bool IsActive)> _dbCategories = new();
    private Dictionary<string, (int Id, bool IsSummary, bool IsActive)> _dbAccounts = new();

    public CustomersExcelParser(IERPDbContext context, ILogger<CustomersExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    private class CustomerLookupDto
    {
        public string NameAr { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? CategoryName { get; set; }
        public string? AccountCode { get; set; }
        public decimal CreditLimit { get; set; }
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        _dbCustomers = await _context.Customers
            .AsNoTracking()
            .Select(c => new
            {
                Key = c.Code.Trim().ToLower(),
                Lookup = new CustomerLookupDto
                {
                    NameAr = c.NameAr,
                    Phone = c.Phone,
                    CategoryName = c.Category != null ? c.Category.NameAr : null,
                    AccountCode = c.Account != null ? c.Account.AccountCode : null,
                    CreditLimit = c.CreditLimit
                }
            })
            .ToDictionaryAsync(x => x.Key, x => x.Lookup, cancellationToken);

        var categories = await _context.CustomerCategories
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

    protected override ParsedCustomerDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedCustomerDto();
        dto.Code = row.Cell(1).GetString().Trim();
        dto.NameAr = row.Cell(2).GetString().Trim();
        dto.NameEn = row.Cell(3).GetString().Trim();
        dto.Phone = NullIfEmpty(row.Cell(4).GetString());
        dto.SecondaryPhone = NullIfEmpty(row.Cell(5).GetString());
        dto.Email = NullIfEmpty(row.Cell(6).GetString());
        dto.Address = NullIfEmpty(row.Cell(7).GetString());
        dto.TaxNumber = NullIfEmpty(row.Cell(8).GetString());
        dto.IdNumber = NullIfEmpty(row.Cell(9).GetString());
        dto.CategoryName = NullIfEmpty(row.Cell(10).GetString());
        dto.AccountCode = NullIfEmpty(row.Cell(11).GetString());

        var creditLimitStr = row.Cell(12).GetString().Trim();
        if (!string.IsNullOrWhiteSpace(creditLimitStr))
        {
            if (decimal.TryParse(creditLimitStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var limit) ||
                decimal.TryParse(creditLimitStr, NumberStyles.Any, CultureInfo.CurrentCulture, out limit))
            {
                dto.CreditLimit = limit;
            }
            else
            {
                dto.AddError($"قيمة الحد الائتماني '{creditLimitStr}' غير صالحة.");
            }
        }

        var pointsStr = row.Cell(13).GetString().Trim();
        if (!string.IsNullOrWhiteSpace(pointsStr))
        {
            if (int.TryParse(pointsStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var pts))
            {
                dto.Points = pts;
            }
            else
            {
                dto.AddError($"قيمة نقاط الولاء '{pointsStr}' غير صالحة.");
            }
        }

        var isActiveStr = row.Cell(14).GetString().Trim();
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

    protected override void ValidateRow(ParsedCustomerDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrWhiteSpace(dto.NameAr))
        {
            dto.AddError("اسم العميل (عربي) مطلوب.");
        }

        if (dto.CreditLimit < 0)
        {
            dto.AddError("الحد الائتماني لا يمكن أن يكون سالباً.");
        }

        if (dto.Points < 0)
        {
            dto.AddError("نقاط الولاء لا يمكن أن تكون سالبة.");
        }

        if (!string.IsNullOrWhiteSpace(dto.Code))
        {
            var normCode = dto.Code.Trim().ToLower();
            if (_dbCustomers.TryGetValue(normCode, out var existing))
            {
                dto.IsUpdate = true;
                dto.AddWarning("رمز العميل موجود مسبقاً، سيتم تحديث بياناته.");
                dto.ExistingNameAr = existing.NameAr;
                dto.ExistingPhone = existing.Phone;
                dto.ExistingCategoryName = existing.CategoryName;
                dto.ExistingAccountCode = existing.AccountCode;
                dto.ExistingCreditLimit = existing.CreditLimit;
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.CategoryName))
        {
            var normCat = dto.CategoryName.Trim().ToLower();
            if (!_dbCategories.TryGetValue(normCat, out var cat))
            {
                dto.AddError($"تصنيف العميل '{dto.CategoryName}' غير موجود في النظام.");
            }
            else if (!cat.IsActive)
            {
                dto.AddError($"تصنيف العميل '{dto.CategoryName}' غير نشط.");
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

    protected override string? GetRowKey(ParsedCustomerDto dto) =>
        string.IsNullOrWhiteSpace(dto.Code) ? null : dto.Code;

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
