using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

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
    public decimal AdjustmentRate { get; set; }
    public int? IntermediaryAccountId { get; set; }
    public bool UseIntermediaryAccount { get; set; }
}

public class CreatePaymentMethodCommandHandler : IRequestHandler<CreatePaymentMethodCommand, int>
{
    private readonly IERPDbContext _context;
    public CreatePaymentMethodCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreatePaymentMethodCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            throw new Exception("كود طريقة الدفع مطلوب.");
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم طريقة الدفع بالعربي مطلوب.");

        var code = request.Code.Trim();
        if (await _context.PaymentMethods.AnyAsync(p => p.Code == code, cancellationToken))
            throw new Exception("كود طريقة الدفع موجود مسبقاً.");

        await PaymentMethodValidationHelper.ValidateAsync(
            _context, request.Type, request.AccountId, request.SafeId, request.BankId,
            request.AdjustmentRate, request.UseIntermediaryAccount, request.IntermediaryAccountId,
            cancellationToken);

        var entity = new ERPSystem.Domain.POS.Entities.PaymentMethod
        {
            Code = code,
            NameAr = request.NameAr.Trim(),
            NameEn = request.NameEn?.Trim(),
            Type = request.Type,
            IsActive = true,
            AccountId = request.AccountId,
            BankId = request.Type == PaymentMethodType.BankCard || request.Type == PaymentMethodType.BankTransfer ? request.BankId : null,
            SafeId = request.Type == PaymentMethodType.Cash ? request.SafeId : null,
            RequiresReference = request.RequiresReference,
            AllowRefund = request.AllowRefund,
            AdjustmentRate = request.AdjustmentRate,
            UseIntermediaryAccount = request.UseIntermediaryAccount,
            IntermediaryAccountId = request.UseIntermediaryAccount ? request.IntermediaryAccountId : null,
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
    public decimal AdjustmentRate { get; set; }
    public int? IntermediaryAccountId { get; set; }
    public bool UseIntermediaryAccount { get; set; }
}

public class UpdatePaymentMethodCommandHandler : IRequestHandler<UpdatePaymentMethodCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePaymentMethodCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePaymentMethodCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            throw new Exception("كود طريقة الدفع مطلوب.");
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم طريقة الدفع بالعربي مطلوب.");

        var entity = await _context.PaymentMethods.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new KeyNotFoundException("طريقة الدفع غير موجودة.");

        var code = request.Code.Trim();
        if (await _context.PaymentMethods.AnyAsync(p => p.Code == code && p.Id != request.Id, cancellationToken))
            throw new Exception("كود طريقة الدفع موجود مسبقاً.");

        await PaymentMethodValidationHelper.ValidateAsync(
            _context, request.Type, request.AccountId, request.SafeId, request.BankId,
            request.AdjustmentRate, request.UseIntermediaryAccount, request.IntermediaryAccountId,
            cancellationToken);

        entity.Code = code;
        entity.NameAr = request.NameAr.Trim();
        entity.NameEn = request.NameEn?.Trim();
        entity.Type = request.Type;
        entity.IsActive = request.IsActive;
        entity.AccountId = request.AccountId;
        entity.BankId = request.Type == PaymentMethodType.BankCard || request.Type == PaymentMethodType.BankTransfer ? request.BankId : null;
        entity.SafeId = request.Type == PaymentMethodType.Cash ? request.SafeId : null;
        entity.RequiresReference = request.RequiresReference;
        entity.AllowRefund = request.AllowRefund;
        entity.AdjustmentRate = request.AdjustmentRate;
        entity.UseIntermediaryAccount = request.UseIntermediaryAccount;
        entity.IntermediaryAccountId = request.UseIntermediaryAccount ? request.IntermediaryAccountId : null;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeletePaymentMethodCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeletePaymentMethodCommandHandler : IRequestHandler<DeletePaymentMethodCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeletePaymentMethodCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeletePaymentMethodCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.PaymentMethods.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new KeyNotFoundException("طريقة الدفع غير موجودة.");

        bool usedInPosPayments = await _context.PosPayments.AsNoTracking().AnyAsync(p => p.PaymentMethodId == request.Id, cancellationToken);
        bool usedInSalesPayments = await _context.SalesInvoicePayments.AsNoTracking().AnyAsync(p => p.PaymentMethodId == request.Id, cancellationToken);
        bool usedInPosConfigs = await _context.PosConfigs.AsNoTracking().AnyAsync(c => c.CashPaymentMethodId == request.Id, cancellationToken)
            || await _context.PosConfigPaymentMethods.AsNoTracking().AnyAsync(c => c.PaymentMethodId == request.Id, cancellationToken);

        if (usedInPosPayments || usedInSalesPayments || usedInPosConfigs)
            throw new Exception("لا يمكن حذف طريقة الدفع لارتباطها بإعدادات أو مدفوعات قائمة. يمكنك تعطيلها بدلاً من الحذف.");

        _context.PaymentMethods.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class PaymentMethodValidationHelper
{
    public static async Task ValidateAsync(
        IERPDbContext context,
        PaymentMethodType type,
        int? accountId,
        int? safeId,
        int? bankId,
        decimal adjustmentRate,
        bool useIntermediary,
        int? intermediaryAccountId,
        CancellationToken cancellationToken)
    {
        if (adjustmentRate < 0 || adjustmentRate > 100)
            throw new Exception("نسبة عمولة البطاقة/التسوية يجب أن تكون بين 0 و 100%.");

        if (useIntermediary && !intermediaryAccountId.HasValue)
            throw new Exception("يرجى اختيار الحساب الوسيط عند تفعيل خيار الحساب الوسيط.");

        if (accountId.HasValue)
        {
            var acc = await context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId.Value, cancellationToken)
                ?? throw new Exception("الحساب المحاسبي غير موجود.");
            if (acc.IsSummary || !acc.IsActive)
                throw new Exception("الحساب المحاسبي المرتبط يجب أن يكون فرعياً ونشطاً.");
        }

        if (useIntermediary && intermediaryAccountId.HasValue)
        {
            var interAcc = await context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == intermediaryAccountId.Value, cancellationToken)
                ?? throw new Exception("الحساب الوسيط غير موجود.");
            if (interAcc.IsSummary || !interAcc.IsActive)
                throw new Exception("الحساب الوسيط يجب أن يكون فرعياً ونشطاً.");
        }

        if (type == PaymentMethodType.Cash && safeId.HasValue)
        {
            var safe = await context.Safes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == safeId.Value, cancellationToken)
                ?? throw new Exception("الخزينة المحددة غير موجودة.");
            if (!safe.IsActive)
                throw new Exception("الخزينة المحددة غير نشطة.");
        }

        if ((type == PaymentMethodType.BankCard || type == PaymentMethodType.BankTransfer) && bankId.HasValue)
        {
            var bank = await context.Banks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bankId.Value, cancellationToken)
                ?? throw new Exception("البنك المحدد غير موجود.");
            if (!bank.IsActive)
                throw new Exception("البنك المحدد غير نشط.");
        }
    }
}
