using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Warehouses.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Warehouses.Queries;

public class GetWarehouseByIdQuery : IRequest<WarehouseDto?>
{
    public int Id { get; set; }
}

public class GetWarehouseByIdQueryHandler : IRequestHandler<GetWarehouseByIdQuery, WarehouseDto?>
{
    private readonly IERPDbContext _context;
    public GetWarehouseByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<WarehouseDto?> Handle(GetWarehouseByIdQuery request, CancellationToken cancellationToken)
    {
        var w = await _context.Warehouses
            .AsNoTracking()
            .Include(w => w.InventoryAccount)
            .FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);

        if (w == null) return null;

        return new WarehouseDto
        {
            Id = w.Id,
            Code = w.Code,
            NameAr = w.NameAr,
            NameEn = w.NameEn,
            Address = w.Address,
            IsActive = w.IsActive,
            InventoryAccountId = w.InventoryAccountId,
            InventoryAccountName = w.InventoryAccount != null
                ? w.InventoryAccount.AccountCode + " - " + w.InventoryAccount.AccountNameAr
                : null
        };
    }
}
