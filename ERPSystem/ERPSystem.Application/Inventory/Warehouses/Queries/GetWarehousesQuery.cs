using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Warehouses.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Warehouses.Queries;

public class GetWarehousesQuery : IRequest<List<WarehouseDto>>
{
    public string? UserId { get; set; }
}

public class GetWarehousesQueryHandler : IRequestHandler<GetWarehousesQuery, List<WarehouseDto>>
{
    private readonly IERPDbContext _context;
    public GetWarehousesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<WarehouseDto>> Handle(GetWarehousesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Warehouses.AsNoTracking();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            var userWarehouseIds = await _context.UserWarehouses
                .Where(uw => uw.UserId == request.UserId)
                .Select(uw => uw.WarehouseId)
                .ToListAsync(cancellationToken);

            if (userWarehouseIds.Any())
            {
                query = query.Where(w => userWarehouseIds.Contains(w.Id));
            }
        }

        return await query
            .OrderBy(w => w.Code)
            .Select(w => new WarehouseDto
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
            })
            .ToListAsync(cancellationToken);
    }
}
