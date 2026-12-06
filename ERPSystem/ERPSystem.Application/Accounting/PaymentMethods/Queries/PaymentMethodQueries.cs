using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Accounting.PaymentMethods.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.PaymentMethods.Queries;

public class GetPaymentMethodsQuery : IRequest<List<PaymentMethodDto>>
{
    public bool OnlyActive { get; set; } = true;
}

public class GetPaymentMethodsQueryHandler : IRequestHandler<GetPaymentMethodsQuery, List<PaymentMethodDto>>
{
    private readonly IERPDbContext _context;
    public GetPaymentMethodsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PaymentMethodDto>> Handle(GetPaymentMethodsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PaymentMethods
            .AsNoTracking()
            .Include(p => p.Account)
            .Include(p => p.IntermediaryAccount)
            .Include(p => p.Bank)
            .Include(p => p.Safe)
            .AsQueryable();

        if (request.OnlyActive)
        {
            query = query.Where(p => p.IsActive);
        }

        var list = await query.ToListAsync(cancellationToken);

        return list.Select(p => new PaymentMethodDto
        {
            Id = p.Id,
            Code = p.Code,
            NameAr = p.NameAr,
            NameEn = p.NameEn,
            Type = p.Type,
            IsActive = p.IsActive,
            AccountId = p.AccountId,
            AccountName = p.Account?.AccountNameAr,
            BankId = p.BankId,
            BankName = p.Bank?.NameAr ?? p.Bank?.NameEn,
            SafeId = p.SafeId,
            SafeName = p.Safe?.NameAr,
            RequiresReference = p.RequiresReference,
            AllowRefund = p.AllowRefund,
            AdjustmentRate = p.AdjustmentRate,
            IntermediaryAccountId = p.IntermediaryAccountId,
            IntermediaryAccountName = p.IntermediaryAccount?.AccountNameAr,
            UseIntermediaryAccount = p.UseIntermediaryAccount
        }).ToList();
    }
}

public class GetPaymentMethodByIdQuery : IRequest<PaymentMethodDto?>
{
    public int Id { get; set; }
}

public class GetPaymentMethodByIdQueryHandler : IRequestHandler<GetPaymentMethodByIdQuery, PaymentMethodDto?>
{
    private readonly IERPDbContext _context;
    public GetPaymentMethodByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PaymentMethodDto?> Handle(GetPaymentMethodByIdQuery request, CancellationToken cancellationToken)
    {
        var p = await _context.PaymentMethods
            .AsNoTracking()
            .Include(x => x.Account)
            .Include(x => x.IntermediaryAccount)
            .Include(x => x.Bank)
            .Include(x => x.Safe)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (p == null) return null;

        return new PaymentMethodDto
        {
            Id = p.Id,
            Code = p.Code,
            NameAr = p.NameAr,
            NameEn = p.NameEn,
            Type = p.Type,
            IsActive = p.IsActive,
            AccountId = p.AccountId,
            AccountName = p.Account?.AccountNameAr,
            BankId = p.BankId,
            BankName = p.Bank?.NameAr ?? p.Bank?.NameEn,
            SafeId = p.SafeId,
            SafeName = p.Safe?.NameAr,
            RequiresReference = p.RequiresReference,
            AllowRefund = p.AllowRefund,
            AdjustmentRate = p.AdjustmentRate,
            IntermediaryAccountId = p.IntermediaryAccountId,
            IntermediaryAccountName = p.IntermediaryAccount?.AccountNameAr,
            UseIntermediaryAccount = p.UseIntermediaryAccount
        };
    }
}
