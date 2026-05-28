using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Items.DTOs;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Items.Queries;

public class GetItemsQuery : IRequest<List<ItemDto>>
{
    public int? CategoryId { get; set; }
    public ItemType? ItemType { get; set; }
    public bool? IsActive { get; set; }
    public string? Search { get; set; }
}

public class GetItemsQueryHandler : IRequestHandler<GetItemsQuery, List<ItemDto>>
{
    private readonly IERPDbContext _context;
    public GetItemsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ItemDto>> Handle(GetItemsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Items.AsNoTracking()
            .Include(i => i.Category)
            .Include(i => i.PrimaryUOM)
            .Include(i => i.SecondaryUOM)
            .AsQueryable();

        if (request.CategoryId.HasValue)
            query = query.Where(i => i.CategoryId == request.CategoryId);
        if (request.ItemType.HasValue)
            query = query.Where(i => i.ItemType == request.ItemType);
        if (request.IsActive.HasValue)
            query = query.Where(i => i.IsActive == request.IsActive);
        if (!string.IsNullOrWhiteSpace(request.Search))
            query = query.Where(i => i.ItemCode.Contains(request.Search) ||
                                     i.NameAr.Contains(request.Search) ||
                                     i.NameEn.Contains(request.Search) ||
                                     (i.Barcode != null && i.Barcode.Contains(request.Search)));

        var items = await query.OrderBy(i => i.ItemCode).ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();

        var balances = await _context.ItemWarehouseBalances
            .AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId))
            .GroupBy(b => b.ItemId)
            .Select(g => new { ItemId = g.Key, TotalQty = g.Sum(b => b.Quantity), TotalVal = g.Sum(b => b.TotalValue) })
            .ToListAsync(cancellationToken);

        var balanceLookup = balances.ToDictionary(b => b.ItemId);

        return items.Select(i =>
        {
            balanceLookup.TryGetValue(i.Id, out var bal);
            return new ItemDto
            {
                Id = i.Id,
                ItemCode = i.ItemCode,
                NameAr = i.NameAr,
                NameEn = i.NameEn,
                Description = i.Description,
                Barcode = i.Barcode,
                ItemType = i.ItemType,
                CategoryId = i.CategoryId,
                CategoryName = i.Category?.NameAr,
                PrimaryUOMId = i.PrimaryUOMId,
                PrimaryUOMName = i.PrimaryUOM.NameAr,
                SecondaryUOMId = i.SecondaryUOMId,
                SecondaryUOMName = i.SecondaryUOM?.NameAr,
                ConversionFactor = i.ConversionFactor,
                ReorderPoint = i.ReorderPoint,
                ReorderQuantity = i.ReorderQuantity,
                MaxStock = i.MaxStock,
                CurrentCost = i.CurrentCost,
                LastPurchaseCost = i.LastPurchaseCost,
                IsActive = i.IsActive,
                TrackInventory = i.TrackInventory,
                TotalQuantity = bal?.TotalQty ?? 0,
                TotalValue = bal?.TotalVal ?? 0
            };
        }).ToList();
    }
}

public class GetItemByIdQuery : IRequest<ItemDto?>
{
    public int Id { get; set; }
}

public class GetItemByIdQueryHandler : IRequestHandler<GetItemByIdQuery, ItemDto?>
{
    private readonly IERPDbContext _context;
    public GetItemByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<ItemDto?> Handle(GetItemByIdQuery request, CancellationToken cancellationToken)
    {
        var item = await _context.Items
            .AsNoTracking()
            .Include(i => i.Category)
            .Include(i => i.PrimaryUOM)
            .Include(i => i.SecondaryUOM)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (item == null) return null;

        var balances = await _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Warehouse)
            .Where(b => b.ItemId == request.Id)
            .ToListAsync(cancellationToken);

        return new ItemDto
        {
            Id = item.Id,
            ItemCode = item.ItemCode,
            NameAr = item.NameAr,
            NameEn = item.NameEn,
            Description = item.Description,
            Barcode = item.Barcode,
            ItemType = item.ItemType,
            CategoryId = item.CategoryId,
            CategoryName = item.Category?.NameAr,
            PrimaryUOMId = item.PrimaryUOMId,
            PrimaryUOMName = item.PrimaryUOM.NameAr,
            SecondaryUOMId = item.SecondaryUOMId,
            SecondaryUOMName = item.SecondaryUOM?.NameAr,
            ConversionFactor = item.ConversionFactor,
            ReorderPoint = item.ReorderPoint,
            ReorderQuantity = item.ReorderQuantity,
            MaxStock = item.MaxStock,
            CurrentCost = item.CurrentCost,
            LastPurchaseCost = item.LastPurchaseCost,
            IsActive = item.IsActive,
            TrackInventory = item.TrackInventory,
            TotalQuantity = balances.Sum(b => b.Quantity),
            TotalValue = balances.Sum(b => b.TotalValue),
            WarehouseBalances = balances.Select(b => new ItemBalanceDto
            {
                WarehouseId = b.WarehouseId,
                WarehouseName = b.Warehouse.NameAr,
                Quantity = b.Quantity,
                ReservedQuantity = b.ReservedQuantity,
                AverageCost = b.AverageCost,
                TotalValue = b.TotalValue
            }).ToList()
        };
    }
}
