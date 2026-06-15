using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.System.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using FluentValidation;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.System.Commands;

public class CreateBranchCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; } = true;
    public int? CostCenterId { get; set; }
    public int? DefaultWarehouseId { get; set; }
    public int RevenueAccountId { get; set; }
    public int CostOfGoodsAccountId { get; set; }
    public int InventoryAccountId { get; set; }
    public int? TaxAccountId { get; set; }
    public int? DiscountAccountId { get; set; }
    public int? CustomerReceivableAccountId { get; set; }
}

public class CreateBranchCommandValidator : AbstractValidator<CreateBranchCommand>
{
    public CreateBranchCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("كود الفرع مطلوب.")
            .MaximumLength(50).WithMessage("كود الفرع لا يمكن أن يتجاوز 50 حرفاً.");

        RuleFor(x => x.NameAr)
            .NotEmpty().WithMessage("الاسم العربي للفرع مطلوب.")
            .MaximumLength(200).WithMessage("الاسم العربي لا يمكن أن يتجاوز 200 حرفاً.");

        RuleFor(x => x.RevenueAccountId)
            .GreaterThan(0).WithMessage("حساب المبيعات/الإيرادات مطلوب للفرع.");

        RuleFor(x => x.CostOfGoodsAccountId)
            .GreaterThan(0).WithMessage("حساب تكلفة البضاعة مطلوب للفرع.");

        RuleFor(x => x.InventoryAccountId)
            .GreaterThan(0).WithMessage("حساب المخزون مطلوب للفرع.");
    }
}

public class CreateBranchCommandHandler : IRequestHandler<CreateBranchCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateBranchCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateBranchCommand request, CancellationToken cancellationToken)
    {
        if (await _context.Branches.AnyAsync(b => b.Code == request.Code, cancellationToken))
            throw new Exception("كود الفرع موجود مسبقاً.");

        var entity = new Branch
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            IsActive = request.IsActive,
            CostCenterId = request.CostCenterId,
            DefaultWarehouseId = request.DefaultWarehouseId,
            RevenueAccountId = request.RevenueAccountId,
            CostOfGoodsAccountId = request.CostOfGoodsAccountId,
            InventoryAccountId = request.InventoryAccountId,
            TaxAccountId = request.TaxAccountId,
            DiscountAccountId = request.DiscountAccountId,
            CustomerReceivableAccountId = request.CustomerReceivableAccountId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Branches.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdateBranchCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; }
    public int? CostCenterId { get; set; }
    public int? DefaultWarehouseId { get; set; }
    public int RevenueAccountId { get; set; }
    public int CostOfGoodsAccountId { get; set; }
    public int InventoryAccountId { get; set; }
    public int? TaxAccountId { get; set; }
    public int? DiscountAccountId { get; set; }
    public int? CustomerReceivableAccountId { get; set; }
}

public class UpdateBranchCommandValidator : AbstractValidator<UpdateBranchCommand>
{
    public UpdateBranchCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("معرف الفرع غير صالح.");
        
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("كود الفرع مطلوب.")
            .MaximumLength(50).WithMessage("كود الفرع لا يمكن أن يتجاوز 50 حرفاً.");

        RuleFor(x => x.NameAr)
            .NotEmpty().WithMessage("الاسم العربي للفرع مطلوب.")
            .MaximumLength(200).WithMessage("الاسم العربي لا يمكن أن يتجاوز 200 حرفاً.");

        RuleFor(x => x.RevenueAccountId)
            .GreaterThan(0).WithMessage("حساب المبيعات/الإيرادات مطلوب للفرع.");

        RuleFor(x => x.CostOfGoodsAccountId)
            .GreaterThan(0).WithMessage("حساب تكلفة البضاعة مطلوب للفرع.");

        RuleFor(x => x.InventoryAccountId)
            .GreaterThan(0).WithMessage("حساب المخزون مطلوب للفرع.");
    }
}

public class UpdateBranchCommandHandler : IRequestHandler<UpdateBranchCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateBranchCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateBranchCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.Branches.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken)
            ?? throw new Exception("الفرع غير موجود.");

        if (await _context.Branches.AnyAsync(b => b.Code == request.Code && b.Id != request.Id, cancellationToken))
            throw new Exception("كود الفرع موجود مسبقاً.");

        entity.Code = request.Code;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.IsActive = request.IsActive;
        entity.CostCenterId = request.CostCenterId;
        entity.DefaultWarehouseId = request.DefaultWarehouseId;
        entity.RevenueAccountId = request.RevenueAccountId;
        entity.CostOfGoodsAccountId = request.CostOfGoodsAccountId;
        entity.InventoryAccountId = request.InventoryAccountId;
        entity.TaxAccountId = request.TaxAccountId;
        entity.DiscountAccountId = request.DiscountAccountId;
        entity.CustomerReceivableAccountId = request.CustomerReceivableAccountId;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteBranchCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteBranchCommandHandler : IRequestHandler<DeleteBranchCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteBranchCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteBranchCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.Branches.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken)
            ?? throw new Exception("الفرع غير موجود.");

        // منع حذف الفرع إذا كان هناك نقاط بيع مرتبطة به
        if (await _context.PosConfigs.AnyAsync(p => p.BranchId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف الفرع لوجود نقاط بيع مرتبطة به.");

        _context.Branches.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
