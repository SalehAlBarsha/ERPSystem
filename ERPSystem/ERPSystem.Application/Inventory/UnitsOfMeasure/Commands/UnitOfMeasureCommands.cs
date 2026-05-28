using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.UnitsOfMeasure.Commands;

public class CreateUnitOfMeasureCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
}

public class CreateUnitOfMeasureCommandHandler : IRequestHandler<CreateUnitOfMeasureCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateUnitOfMeasureCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateUnitOfMeasureCommand request, CancellationToken cancellationToken)
    {
        if (await _context.UnitsOfMeasure.AnyAsync(u => u.Code == request.Code, cancellationToken))
            throw new Exception("كود وحدة القياس موجود مسبقاً.");

        var entity = new UnitOfMeasure
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            CreatedAt = DateTime.UtcNow
        };
        _context.UnitsOfMeasure.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdateUnitOfMeasureCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class UpdateUnitOfMeasureCommandHandler : IRequestHandler<UpdateUnitOfMeasureCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateUnitOfMeasureCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateUnitOfMeasureCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.UnitsOfMeasure.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("وحدة القياس غير موجودة.");

        if (await _context.UnitsOfMeasure.AnyAsync(u => u.Code == request.Code && u.Id != request.Id, cancellationToken))
            throw new Exception("كود وحدة القياس موجود مسبقاً.");

        entity.Code = request.Code;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.IsActive = request.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteUnitOfMeasureCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteUnitOfMeasureCommandHandler : IRequestHandler<DeleteUnitOfMeasureCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteUnitOfMeasureCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteUnitOfMeasureCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.UnitsOfMeasure.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("وحدة القياس غير موجودة.");

        if (await _context.Items.AnyAsync(i => i.PrimaryUOMId == request.Id || i.SecondaryUOMId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف وحدة قياس مرتبطة بأصناف.");

        _context.UnitsOfMeasure.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
