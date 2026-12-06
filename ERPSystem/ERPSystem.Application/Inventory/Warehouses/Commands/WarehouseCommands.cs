using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Warehouses.Commands;

public class CreateWarehouseCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Address { get; set; }
    public int? InventoryAccountId { get; set; }
}

public class CreateWarehouseCommandHandler : IRequestHandler<CreateWarehouseCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateWarehouseCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateWarehouseCommand request, CancellationToken cancellationToken)
    {
        if (await _context.Warehouses.AnyAsync(w => w.Code == request.Code, cancellationToken))
            throw new Exception("كود المستودع موجود مسبقاً.");

        var entity = new Warehouse
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Address = request.Address,
            InventoryAccountId = request.InventoryAccountId,
            CreatedAt = DateTime.UtcNow
        };
        _context.Warehouses.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdateWarehouseCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Address { get; set; }
    public int? InventoryAccountId { get; set; }
    public bool IsActive { get; set; }
}

public class UpdateWarehouseCommandHandler : IRequestHandler<UpdateWarehouseCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateWarehouseCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateWarehouseCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.Warehouses.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("المستودع غير موجود.");

        if (await _context.Warehouses.AnyAsync(w => w.Code == request.Code && w.Id != request.Id, cancellationToken))
            throw new Exception("كود المستودع موجود مسبقاً.");

        entity.Code = request.Code;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.Address = request.Address;
        entity.InventoryAccountId = request.InventoryAccountId;
        entity.IsActive = request.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteWarehouseCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteWarehouseCommandHandler : IRequestHandler<DeleteWarehouseCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteWarehouseCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteWarehouseCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.Warehouses.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("المستودع غير موجود.");

        if (await _context.ItemWarehouseBalances.AnyAsync(b => b.WarehouseId == request.Id && (b.Quantity != 0 || b.ReservedQuantity != 0), cancellationToken))
            throw new Exception("لا يمكن حذف مستودع يحتوي على أرصدة أو كميات محجوزة.");

        if (await _context.InventoryMovements.AnyAsync(m => m.WarehouseId == request.Id || m.DestinationWarehouseId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مستودع مرتبط بحركات مخزنية.");

        if (await _context.PhysicalCounts.AnyAsync(c => c.WarehouseId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مستودع مرتبط بجلسات جرد فعلي.");

        if (await _context.GoodsReceipts.AnyAsync(g => g.WarehouseId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مستودع مرتبط بمحاضر استلام.");

        if (await _context.SalesInvoices.AnyAsync(s => s.WarehouseId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مستودع مرتبط بفواتير مبيعات.");

        if (await _context.Branches.AnyAsync(b => b.DefaultWarehouseId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مستودع مرتبط كـ مستودع افتراضي لفرع.");

        if (await _context.PosConfigWarehouses.AnyAsync(p => p.WarehouseId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مستودع مرتبط بنقاط البيع.");

        var userWarehouses = await _context.UserWarehouses.Where(uw => uw.WarehouseId == request.Id).ToListAsync(cancellationToken);
        if (userWarehouses.Any())
            _context.UserWarehouses.RemoveRange(userWarehouses);

        _context.Warehouses.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
