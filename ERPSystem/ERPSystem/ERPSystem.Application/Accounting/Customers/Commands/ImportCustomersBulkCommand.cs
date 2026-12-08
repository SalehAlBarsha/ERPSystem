using ERPSystem.Application.Accounting.Customers.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Accounting.Customers.Commands;

public class ImportCustomersBulkCommand : IRequest<ExcelImportResult>
{
    public List<ParsedCustomerDto> Customers { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
    public Func<int, int, string, Task>? OnProgress { get; set; }
}

public class ImportCustomersBulkCommandHandler : IRequestHandler<ImportCustomersBulkCommand, ExcelImportResult>
{
    private readonly CustomersExcelImportService _importService;

    public ImportCustomersBulkCommandHandler(CustomersExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportCustomersBulkCommand request, CancellationToken cancellationToken)
    {
        return await _importService.ImportAsync(
            request.Customers,
            request.FileName,
            request.ImportedBy,
            request.OnProgress,
            cancellationToken);
    }
}

public class CustomersExcelImportService : ExcelImportServiceBase<ParsedCustomerDto>
{
    private Dictionary<string, int> _existingCustomerIds = new();
    private Dictionary<string, (int Id, bool IsActive)> _categoryMap = new();
    private Dictionary<string, (int Id, bool IsSummary, bool IsActive)> _accountMap = new();
    private HashSet<string> _usedCodes = new(StringComparer.OrdinalIgnoreCase);
    private int _nextAutoCodeNumber = 1;

    protected override string ModuleName => "Customers";

    public CustomersExcelImportService(IERPDbContext context, ILogger<CustomersExcelImportService> logger)
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedCustomerDto> validItems, CancellationToken cancellationToken)
    {
        var existingCustomers = await _context.Customers
            .AsNoTracking()
            .Select(c => new { c.Id, c.Code })
            .ToListAsync(cancellationToken);

        _existingCustomerIds = existingCustomers.ToDictionary(c => c.Code.Trim().ToLower(), c => c.Id);
        _usedCodes = existingCustomers.Select(c => c.Code.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        int maxNum = 0;
        foreach (var c in existingCustomers)
        {
            if (c.Code.StartsWith("C", StringComparison.OrdinalIgnoreCase) &&
                c.Code.Length > 1 &&
                int.TryParse(c.Code[1..], out int parsed) &&
                parsed > maxNum)
            {
                maxNum = parsed;
            }
        }
        _nextAutoCodeNumber = maxNum + 1;

        var categories = await _context.CustomerCategories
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

    protected override async Task<bool?> ProcessItemAsync(ParsedCustomerDto dto, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(dto.NameAr))
            throw new Exception("اسم العميل بالعربي مطلوب.");

        if (dto.CreditLimit < 0)
            throw new Exception($"الحد الائتماني لا يمكن أن يكون سالباً للعميل '{dto.NameAr}'.");

        if (dto.Points < 0)
            throw new Exception($"نقاط الولاء لا يمكن أن تكون سالبة للعميل '{dto.NameAr}'.");

        int? categoryId = null;
        if (!string.IsNullOrWhiteSpace(dto.CategoryName))
        {
            var normCat = dto.CategoryName.Trim().ToLower();
            if (!_categoryMap.TryGetValue(normCat, out var cat))
                throw new Exception($"تصنيف العميل '{dto.CategoryName}' غير موجود.");
            if (!cat.IsActive)
                throw new Exception($"تصنيف العميل '{dto.CategoryName}' غير نشط.");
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
        if (!string.IsNullOrWhiteSpace(code) && _existingCustomerIds.TryGetValue(code.ToLower(), out var existingId))
        {
            var existing = await _context.Customers.FindAsync(new object[] { existingId }, cancellationToken)
                ?? throw new Exception($"العميل '{code}' غير موجود.");

            existing.NameAr = dto.NameAr.Trim();
            existing.NameEn = dto.NameEn?.Trim() ?? string.Empty;
            existing.Phone = dto.Phone?.Trim();
            existing.SecondaryPhone = dto.SecondaryPhone?.Trim();
            existing.Email = dto.Email?.Trim();
            existing.Address = dto.Address?.Trim();
            existing.TaxNumber = dto.TaxNumber?.Trim();
            existing.IdNumber = dto.IdNumber?.Trim();
            existing.CategoryId = categoryId;
            existing.AccountId = accountId;
            existing.CreditLimit = dto.CreditLimit;
            existing.Points = dto.Points;
            existing.IsActive = dto.IsActive;
            existing.UpdatedAt = DateTime.UtcNow;

            return true;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                code = $"C{_nextAutoCodeNumber:D6}";
                while (_usedCodes.Contains(code))
                {
                    _nextAutoCodeNumber++;
                    code = $"C{_nextAutoCodeNumber:D6}";
                }
                _nextAutoCodeNumber++;
            }

            _usedCodes.Add(code);

            var customer = new Customer
            {
                Code = code,
                NameAr = dto.NameAr.Trim(),
                NameEn = dto.NameEn?.Trim() ?? string.Empty,
                Phone = dto.Phone?.Trim(),
                SecondaryPhone = dto.SecondaryPhone?.Trim(),
                Email = dto.Email?.Trim(),
                Address = dto.Address?.Trim(),
                TaxNumber = dto.TaxNumber?.Trim(),
                IdNumber = dto.IdNumber?.Trim(),
                CategoryId = categoryId,
                AccountId = accountId,
                CreditLimit = dto.CreditLimit,
                Points = dto.Points,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _context.Customers.Add(customer);
            return false;
        }
    }

    protected override string GetItemDisplayKey(ParsedCustomerDto dto) =>
        string.IsNullOrWhiteSpace(dto.Code) ? dto.NameAr : dto.Code;
}
