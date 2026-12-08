using ERPSystem.Application.Accounting.Vendors.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Accounting.Vendors.Commands;

public class ImportVendorsBulkCommand : IRequest<ExcelImportResult>
{
    public List<ParsedVendorDto> Vendors { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
    public Func<int, int, string, Task>? OnProgress { get; set; }
}

public class ImportVendorsBulkCommandHandler : IRequestHandler<ImportVendorsBulkCommand, ExcelImportResult>
{
    private readonly VendorsExcelImportService _importService;

    public ImportVendorsBulkCommandHandler(VendorsExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportVendorsBulkCommand request, CancellationToken cancellationToken)
    {
        return await _importService.ImportAsync(
            request.Vendors,
            request.FileName,
            request.ImportedBy,
            request.OnProgress,
            cancellationToken);
    }
}

public class VendorsExcelImportService : ExcelImportServiceBase<ParsedVendorDto>
{
    private Dictionary<string, int> _existingVendorIds = new();
    private Dictionary<string, (int Id, bool IsActive)> _categoryMap = new();
    private Dictionary<string, (int Id, bool IsSummary, bool IsActive)> _accountMap = new();
    private HashSet<string> _usedCodes = new(StringComparer.OrdinalIgnoreCase);
    private int _nextAutoCodeNumber = 1;

    protected override string ModuleName => "Vendors";

    public VendorsExcelImportService(IERPDbContext context, ILogger<VendorsExcelImportService> logger)
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedVendorDto> validItems, CancellationToken cancellationToken)
    {
        var existingVendors = await _context.Vendors
            .AsNoTracking()
            .Select(v => new { v.Id, v.Code })
            .ToListAsync(cancellationToken);

        _existingVendorIds = existingVendors.ToDictionary(v => v.Code.Trim().ToLower(), v => v.Id);
        _usedCodes = existingVendors.Select(v => v.Code.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        int maxNum = 0;
        foreach (var v in existingVendors)
        {
            if (v.Code.StartsWith("V", StringComparison.OrdinalIgnoreCase) &&
                v.Code.Length > 1 &&
                int.TryParse(v.Code[1..], out int parsed) &&
                parsed > maxNum)
            {
                maxNum = parsed;
            }
        }
        _nextAutoCodeNumber = maxNum + 1;

        var categories = await _context.VendorCategories
            .AsNoTracking()
            .Select(c => new { c.Id, c.Code, c.NameAr, c.NameEn, c.IsActive })
            .ToListAsync(cancellationToken);

        _categoryMap = new Dictionary<string, (int Id, bool IsActive)>();
        foreach (var cat in categories)
        {
            if (!string.IsNullOrWhiteSpace(cat.NameAr))
                _categoryMap.TryAdd(cat.NameAr.Trim().ToLower(), (cat.Id, cat.IsActive));
            if (!string.IsNullOrWhiteSpace(cat.NameEn))
                _categoryMap.TryAdd(cat.NameEn.Trim().ToLower(), (cat.Id, cat.IsActive));
            if (!string.IsNullOrWhiteSpace(cat.Code))
                _categoryMap.TryAdd(cat.Code.Trim().ToLower(), (cat.Id, cat.IsActive));
        }

        _accountMap = await _context.Accounts
            .AsNoTracking()
            .ToDictionaryAsync(
                a => a.AccountCode.Trim().ToLower(),
                a => (a.Id, a.IsSummary, a.IsActive),
                cancellationToken);
    }

    protected override async Task<bool?> ProcessItemAsync(ParsedVendorDto dto, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(dto.NameAr))
            throw new Exception("اسم المورد بالعربي مطلوب.");

        int? categoryId = null;
        if (!string.IsNullOrWhiteSpace(dto.CategoryName))
        {
            var normCat = dto.CategoryName.Trim().ToLower();
            if (!_categoryMap.TryGetValue(normCat, out var cat))
                throw new Exception($"تصنيف المورد '{dto.CategoryName}' غير موجود.");
            if (!cat.IsActive)
                throw new Exception($"تصنيف المورد '{dto.CategoryName}' غير نشط.");
            categoryId = cat.Id;
        }

        int? accountId = null;
        if (!string.IsNullOrWhiteSpace(dto.AccountCode))
        {
            var normAcc = dto.AccountCode.Trim().ToLower();
            if (!_accountMap.TryGetValue(normAcc, out var acc))
                throw new Exception($"الحساب المحاسبي '{dto.AccountCode}' غير موجود.");
            if (acc.IsSummary || !acc.IsActive)
                throw new Exception($"الحساب المحاسبي '{dto.AccountCode}' يجب أن يكون حساباً فرعياً نشطاً.");
            accountId = acc.Id;
        }

        var code = dto.Code?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(code) && _existingVendorIds.TryGetValue(code.ToLower(), out var existingId))
        {
            var existing = await _context.Vendors.FindAsync(new object[] { existingId }, cancellationToken)
                ?? throw new Exception($"المورد '{code}' غير موجود.");

            existing.NameAr = dto.NameAr.Trim();
            existing.NameEn = dto.NameEn?.Trim() ?? string.Empty;
            existing.Phone = dto.Phone?.Trim();
            existing.Email = dto.Email?.Trim();
            existing.Address = dto.Address?.Trim();
            existing.TaxNumber = dto.TaxNumber?.Trim();
            existing.CategoryId = categoryId;
            existing.AccountId = accountId;
            existing.IsActive = dto.IsActive;
            existing.UpdatedAt = DateTime.UtcNow;

            return true;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                code = $"V{_nextAutoCodeNumber:D6}";
                while (_usedCodes.Contains(code))
                {
                    _nextAutoCodeNumber++;
                    code = $"V{_nextAutoCodeNumber:D6}";
                }
                _nextAutoCodeNumber++;
            }

            _usedCodes.Add(code);

            var vendor = new Vendor
            {
                Code = code,
                NameAr = dto.NameAr.Trim(),
                NameEn = dto.NameEn?.Trim() ?? string.Empty,
                Phone = dto.Phone?.Trim(),
                Email = dto.Email?.Trim(),
                Address = dto.Address?.Trim(),
                TaxNumber = dto.TaxNumber?.Trim(),
                CategoryId = categoryId,
                AccountId = accountId,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _context.Vendors.Add(vendor);
            return false;
        }
    }

    protected override string GetItemDisplayKey(ParsedVendorDto dto) =>
        string.IsNullOrWhiteSpace(dto.Code) ? dto.NameAr : dto.Code;
}
