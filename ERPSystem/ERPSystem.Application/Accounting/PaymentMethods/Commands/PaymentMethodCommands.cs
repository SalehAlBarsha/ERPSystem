using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.POS.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.PaymentMethods.Commands;

public class CreatePaymentMethodCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public PaymentMethodType Type { get; set; }
    public int? AccountId { get; set; }
    public int? BankId { get; set; }
    public int? SafeId { get; set; }
    public bool RequiresReference { get; set; }
    public bool AllowRefund { get; set; } = true;
}

public class CreatePaymentMethodCommandHandler : IRequestHandler<CreatePaymentMethodCommand, int>
{
    private readonly IERPDbContext _context;
    public CreatePaymentMethodCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreatePaymentMethodCommand request, CancellationToken cancellationToken)
    {
        if (await _context.PaymentMethods.AnyAsync(p => p.Code == request.Code, cancellationToken))
            throw new Exception("كود طريقة الدفع موجود مسبقاً.");

        var entity = new ERPSystem.Domain.POS.Entities.PaymentMethod
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Type = request.Type,
            IsActive = true,
            AccountId = request.AccountId,
            BankId = request.BankId,
            SafeId = request.SafeId,
            RequiresReference = request.RequiresReference,
            AllowRefund = request.AllowRefund,
            CreatedAt = DateTime.UtcNow
        };

        _context.PaymentMethods.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdatePaymentMethodCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public PaymentMethodType Type { get; set; }
    public bool IsActive { get; set; }
    public int? AccountId { get; set; }
    public int? BankId { get; set; }
    public int? SafeId { get; set; }
    public bool RequiresReference { get; set; }
    public bool AllowRefund { get; set; }
}

public class UpdatePaymentMethodCommandHandler : IRequestHandler<UpdatePaymentMethodCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePaymentMethodCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePaymentMethodCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.PaymentMethods.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("طريقة الدفع غير موجودة.");

        if (await _context.PaymentMethods.AnyAsync(p => p.Code == request.Code && p.Id != request.Id, cancellationToken))
            throw new Exception("كود طريقة الدفع موجود مسبقاً.");

        entity.Code = request.Code;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.Type = request.Type;
        entity.IsActive = request.IsActive;
        entity.AccountId = request.AccountId;
        entity.BankId = request.BankId;
        entity.SafeId = request.SafeId;
        entity.RequiresReference = request.RequiresReference;
        entity.AllowRefund = request.AllowRefund;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
