using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.System.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Currencies;

public class CurrencyDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; }
    public bool IsBaseCurrency { get; set; }
    public bool IsActive { get; set; }
}

public class GetCurrenciesQuery : IRequest<List<CurrencyDto>> { }

public class GetCurrenciesQueryHandler : IRequestHandler<GetCurrenciesQuery, List<CurrencyDto>>
{
    private readonly IERPDbContext _context;
    public GetCurrenciesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<CurrencyDto>> Handle(GetCurrenciesQuery request, CancellationToken cancellationToken)
    {
        return await _context.Currencies
            .AsNoTracking()
            .OrderByDescending(c => c.IsBaseCurrency).ThenBy(c => c.Code)
            .Select(c => new CurrencyDto
            {
                Id = c.Id, Code = c.Code, NameAr = c.NameAr, NameEn = c.NameEn,
                ExchangeRate = c.ExchangeRate, IsBaseCurrency = c.IsBaseCurrency, IsActive = c.IsActive
            })
            .ToListAsync(cancellationToken);
    }
}

public class CreateCurrencyCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; } = 1m;
    public bool IsBaseCurrency { get; set; }
}

public class CreateCurrencyCommandHandler : IRequestHandler<CreateCurrencyCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateCurrencyCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateCurrencyCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code) || code.Length > 3)
            throw new Exception("رمز العملة مطلوب ويجب ألا يتجاوز 3 أحرف (مثال: LYD).");
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم العملة بالعربية مطلوب.");
        if (request.ExchangeRate <= 0)
            throw new Exception("سعر الصرف يجب أن يكون أكبر من صفر.");

        if (await _context.Currencies.AnyAsync(c => c.Code == code, cancellationToken))
            throw new Exception($"رمز العملة '{code}' موجود مسبقاً.");

        if (request.IsBaseCurrency)
        {
            var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
            if (baseCurr != null) baseCurr.IsBaseCurrency = false;
        }

        var curr = new Currency
        {
            Code = code,
            NameAr = request.NameAr.Trim(),
            NameEn = request.NameEn?.Trim() ?? string.Empty,
            ExchangeRate = request.IsBaseCurrency ? 1m : request.ExchangeRate,
            IsBaseCurrency = request.IsBaseCurrency,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.Currencies.Add(curr);
        if (request.IsBaseCurrency)
        {
            await CurrencySyncHelper.SyncDefaultCurrencySettingAsync(_context, curr.Code, cancellationToken);
        }
        await _context.SaveChangesAsync(cancellationToken);
        return curr.Id;
    }
}

public class UpdateCurrencyCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; }
    public bool IsBaseCurrency { get; set; }
    public bool IsActive { get; set; }
}

public class UpdateCurrencyCommandHandler : IRequestHandler<UpdateCurrencyCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateCurrencyCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateCurrencyCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code) || code.Length > 3)
            throw new Exception("رمز العملة مطلوب ويجب ألا يتجاوز 3 أحرف.");
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم العملة بالعربية مطلوب.");
        if (request.ExchangeRate <= 0)
            throw new Exception("سعر الصرف يجب أن يكون أكبر من صفر.");

        var curr = await _context.Currencies.FindAsync(new object[] { request.Id }, cancellationToken);
        if (curr == null) throw new Exception("العملة غير موجودة");

        if (await _context.Currencies.AnyAsync(c => c.Code == code && c.Id != request.Id, cancellationToken))
            throw new Exception($"رمز العملة '{code}' موجود مسبقاً.");

        if (curr.IsBaseCurrency && !request.IsBaseCurrency)
        {
            bool hasAnotherBase = await _context.Currencies.AnyAsync(c => c.IsBaseCurrency && c.Id != request.Id, cancellationToken);
            if (!hasAnotherBase)
                throw new Exception("لا يمكن إلغاء العملة الأساسية الوحيدة. قم بتعيين عملة أخرى كعملة أساسية أولاً.");
        }

        if (request.IsBaseCurrency && !request.IsActive)
            throw new Exception("لا يمكن تعطيل العملة الأساسية للنظام.");

        if (request.IsBaseCurrency && !curr.IsBaseCurrency)
        {
            var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
            if (baseCurr != null) baseCurr.IsBaseCurrency = false;
        }

        curr.Code = code;
        curr.NameAr = request.NameAr.Trim();
        curr.NameEn = request.NameEn?.Trim() ?? string.Empty;
        curr.ExchangeRate = request.IsBaseCurrency ? 1m : request.ExchangeRate;
        curr.IsBaseCurrency = request.IsBaseCurrency;
        curr.IsActive = request.IsActive;
        curr.UpdatedAt = DateTime.UtcNow;

        if (request.IsBaseCurrency)
        {
            await CurrencySyncHelper.SyncDefaultCurrencySettingAsync(_context, curr.Code, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteCurrencyCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteCurrencyCommandHandler : IRequestHandler<DeleteCurrencyCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteCurrencyCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteCurrencyCommand request, CancellationToken cancellationToken)
    {
        var curr = await _context.Currencies.FindAsync(new object[] { request.Id }, cancellationToken);
        if (curr == null) throw new Exception("العملة غير موجودة");

        if (curr.IsBaseCurrency) throw new Exception("لا يمكن حذف العملة الأساسية للنظام");

        if (await _context.JournalEntries.AnyAsync(j => j.CurrencyId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف هذه العملة لارتباطها بقيود يومية.");

        _context.Currencies.Remove(curr);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class CurrencySyncHelper
{
    public static async Task SyncDefaultCurrencySettingAsync(IERPDbContext context, string code, CancellationToken cancellationToken)
    {
        var setting = await context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == "DefaultCurrency", cancellationToken);
        if (setting == null)
        {
            context.SystemSettings.Add(new SystemSetting
            {
                Key = "DefaultCurrency",
                Value = code,
                Group = "Accounting",
                Description = "العملة الافتراضية للنظام"
            });
        }
        else
        {
            setting.Value = code;
            setting.Group = "Accounting";
        }
    }
}
