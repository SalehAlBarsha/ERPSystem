using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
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
        if (await _context.Currencies.AnyAsync(c => c.Code == request.Code, cancellationToken))
            throw new Exception($"رمز العملة '{request.Code}' موجود مسبقاً.");

        if (request.IsBaseCurrency)
        {
            var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
            if (baseCurr != null) baseCurr.IsBaseCurrency = false;
        }

        var curr = new Currency
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            ExchangeRate = request.ExchangeRate,
            IsBaseCurrency = request.IsBaseCurrency,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.Currencies.Add(curr);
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
        var curr = await _context.Currencies.FindAsync(new object[] { request.Id }, cancellationToken);
        if (curr == null) throw new Exception("العملة غير موجودة");

        if (await _context.Currencies.AnyAsync(c => c.Code == request.Code && c.Id != request.Id, cancellationToken))
            throw new Exception($"رمز العملة '{request.Code}' موجود مسبقاً.");

        if (request.IsBaseCurrency && !curr.IsBaseCurrency)
        {
            var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
            if (baseCurr != null) baseCurr.IsBaseCurrency = false;
        }

        curr.Code = request.Code;
        curr.NameAr = request.NameAr;
        curr.NameEn = request.NameEn;
        curr.ExchangeRate = request.ExchangeRate;
        curr.IsBaseCurrency = request.IsBaseCurrency;
        curr.IsActive = request.IsActive;
        curr.UpdatedAt = DateTime.UtcNow;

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

        _context.Currencies.Remove(curr);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
