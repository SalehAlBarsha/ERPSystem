using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Items.DTOs;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ERPSystem.Application.Common.Models;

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
            .Include(i => i.Barcodes)
                .ThenInclude(b => b.UnitOfMeasure)
            .AsQueryable();

        if (request.CategoryId.HasValue)
            query = query.Where(i => i.CategoryId == request.CategoryId);
        if (request.ItemType.HasValue)
            query = query.Where(i => i.ItemType == request.ItemType);
        if (request.IsActive.HasValue)
            query = query.Where(i => i.IsActive == request.IsActive);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchParts = request.Search.Split('*', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => !string.IsNullOrEmpty(p))
                .ToList();

            foreach (var part in searchParts)
            {
                var localPart = part;
                query = query.Where(i => i.ItemCode.Contains(localPart) ||
                                         i.NameAr.Contains(localPart) ||
                                         i.NameEn.Contains(localPart) ||
                                         (i.Barcode != null && i.Barcode.Contains(localPart)) ||
                                         i.Barcodes.Any(b => b.Barcode.Contains(localPart)));
            }
        }

        var items = await query.OrderBy(i => i.ItemCode).ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();

        var warehouseBalancesList = await _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Warehouse)
            .Where(b => itemIds.Contains(b.ItemId))
            .ToListAsync(cancellationToken);

        var balancesByItem = warehouseBalancesList
            .GroupBy(b => b.ItemId)
            .ToDictionary(
                g => g.Key,
                g => new 
                { 
                    TotalQty = g.Sum(b => b.Quantity), 
                    TotalVal = g.Sum(b => b.TotalValue),
                    Balances = g.Select(wb => new ItemBalanceDto
                    {
                        WarehouseId = wb.WarehouseId,
                        WarehouseName = wb.Warehouse?.NameAr ?? string.Empty,
                        Quantity = wb.Quantity,
                        ReservedQuantity = wb.ReservedQuantity,
                        AverageCost = wb.AverageCost,
                        TotalValue = wb.TotalValue
                    }).ToList()
                }
            );

        return items.Select(i =>
        {
            balancesByItem.TryGetValue(i.Id, out var bal);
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
                PrimaryUOMCode = i.PrimaryUOM.Code,
                PrimaryUOMName = i.PrimaryUOM.NameAr,
                SecondaryUOMId = i.SecondaryUOMId,
                SecondaryUOMCode = i.SecondaryUOM?.Code,
                SecondaryUOMName = i.SecondaryUOM?.NameAr,
                ConversionFactor = i.ConversionFactor,
                MinStock = i.MinStock,
                ReorderPoint = i.ReorderPoint,
                ReorderQuantity = i.ReorderQuantity,
                MaxStock = i.MaxStock,
                CostingMethod = i.CostingMethod,
                CurrentCost = i.CurrentCost,
                LastPurchaseCost = i.LastPurchaseCost,
                IsActive = i.IsActive,
                TrackInventory = i.TrackInventory,
                IsBatchTracked = i.IsBatchTracked,
                IsSerialTracked = i.IsSerialTracked,
                Barcodes = i.Barcodes.Select(b => new ItemBarcodeDto
                {
                    Id = b.Id,
                    Barcode = b.Barcode,
                    UnitOfMeasureId = b.UnitOfMeasureId,
                    UnitOfMeasureName = b.UnitOfMeasure != null ? b.UnitOfMeasure.NameAr : null,
                    Description = b.Description
                }).ToList(),
                TotalQuantity = bal?.TotalQty ?? 0,
                TotalValue = bal?.TotalVal ?? 0,
                WarehouseBalances = bal?.Balances ?? new List<ItemBalanceDto>()
            };
        }).ToList();
    }
}

public class GetItemsPagedQuery : IRequest<PagedResult<ItemDto>>
{
    public int? CategoryId { get; set; }
    public ItemType? ItemType { get; set; }
    public bool? IsActive { get; set; }
    public string? Search { get; set; }
    public int? WarehouseId { get; set; }
    public bool? OnlyWithBalance { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 10;
    public string? SortLabel { get; set; }
    public string? SortDirection { get; set; }
}

public class GetItemsPagedQueryHandler : IRequestHandler<GetItemsPagedQuery, PagedResult<ItemDto>>
{
    private readonly IERPDbContext _context;
    public GetItemsPagedQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<ItemDto>> Handle(GetItemsPagedQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Items.AsNoTracking()
            .Include(i => i.Category)
            .Include(i => i.PrimaryUOM)
            .Include(i => i.SecondaryUOM)
            .Include(i => i.Barcodes)
                .ThenInclude(b => b.UnitOfMeasure)
            .AsQueryable();

        if (request.CategoryId.HasValue)
            query = query.Where(i => i.CategoryId == request.CategoryId);
        if (request.ItemType.HasValue)
            query = query.Where(i => i.ItemType == request.ItemType);
        if (request.IsActive.HasValue)
            query = query.Where(i => i.IsActive == request.IsActive);
        if (request.WarehouseId.HasValue && request.OnlyWithBalance == true)
            query = query.Where(i => _context.ItemWarehouseBalances.Any(b => b.ItemId == i.Id && b.WarehouseId == request.WarehouseId && b.Quantity > 0));
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchParts = request.Search.Split('*', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => !string.IsNullOrEmpty(p))
                .ToList();

            foreach (var part in searchParts)
            {
                var localPart = part;
                query = query.Where(i => i.ItemCode.Contains(localPart) ||
                                         i.NameAr.Contains(localPart) ||
                                         i.NameEn.Contains(localPart) ||
                                         (i.Barcode != null && i.Barcode.Contains(localPart)) ||
                                         i.Barcodes.Any(b => b.Barcode.Contains(localPart)));
            }
        }

        var totalItems = await query.CountAsync(cancellationToken);

        // Sorting
        if (!string.IsNullOrWhiteSpace(request.SortLabel))
        {
            query = request.SortLabel switch
            {
                "ItemCode" => request.SortDirection == "Descending" ? query.OrderByDescending(i => i.ItemCode) : query.OrderBy(i => i.ItemCode),
                "NameAr" => request.SortDirection == "Descending" ? query.OrderByDescending(i => i.NameAr) : query.OrderBy(i => i.NameAr),
                "ItemType" => request.SortDirection == "Descending" ? query.OrderByDescending(i => i.ItemType) : query.OrderBy(i => i.ItemType),
                "CategoryName" => request.SortDirection == "Descending" ? query.OrderByDescending(i => i.Category.NameAr) : query.OrderBy(i => i.Category.NameAr),
                "PrimaryUOMName" => request.SortDirection == "Descending" ? query.OrderByDescending(i => i.PrimaryUOM.NameAr) : query.OrderBy(i => i.PrimaryUOM.NameAr),
                "IsActive" => request.SortDirection == "Descending" ? query.OrderByDescending(i => i.IsActive) : query.OrderBy(i => i.IsActive),
                _ => request.SortDirection == "Descending" ? query.OrderByDescending(i => i.ItemCode) : query.OrderBy(i => i.ItemCode)
            };
        }
        else
        {
            query = query.OrderBy(i => i.ItemCode);
        }

        var itemsQuery = query;
        if (request.PageSize > 0)
        {
            itemsQuery = itemsQuery.Skip(request.PageNumber * request.PageSize).Take(request.PageSize);
        }

        var items = await itemsQuery.ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();

        var warehouseBalancesList = await _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Warehouse)
            .Where(b => itemIds.Contains(b.ItemId))
            .ToListAsync(cancellationToken);

        var balanceLookup = warehouseBalancesList
            .GroupBy(b => b.ItemId)
            .ToDictionary(
                g => g.Key,
                g => new { TotalQty = g.Sum(b => b.Quantity), TotalVal = g.Sum(b => b.TotalValue) }
            );

        var warehouseBalancesMap = new Dictionary<int, decimal>();
        if (request.WarehouseId.HasValue)
        {
            warehouseBalancesMap = warehouseBalancesList
                .Where(b => b.WarehouseId == request.WarehouseId.Value)
                .ToDictionary(b => b.ItemId, b => b.AverageCost);
        }

        var mappedItems = items.Select(i =>
        {
            balanceLookup.TryGetValue(i.Id, out var bal);
            decimal costPrice = i.CurrentCost;
            if (request.WarehouseId.HasValue && warehouseBalancesMap.TryGetValue(i.Id, out var whCost) && whCost > 0)
            {
                costPrice = whCost;
            }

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
                PrimaryUOMCode = i.PrimaryUOM.Code,
                PrimaryUOMName = i.PrimaryUOM.NameAr,
                SecondaryUOMId = i.SecondaryUOMId,
                SecondaryUOMCode = i.SecondaryUOM?.Code,
                SecondaryUOMName = i.SecondaryUOM?.NameAr,
                ConversionFactor = i.ConversionFactor,
                MinStock = i.MinStock,
                ReorderPoint = i.ReorderPoint,
                ReorderQuantity = i.ReorderQuantity,
                MaxStock = i.MaxStock,
                CostingMethod = i.CostingMethod,
                CurrentCost = costPrice,
                LastPurchaseCost = i.LastPurchaseCost,
                IsActive = i.IsActive,
                TrackInventory = i.TrackInventory,
                IsBatchTracked = i.IsBatchTracked,
                IsSerialTracked = i.IsSerialTracked,
                Barcodes = i.Barcodes.Select(b => new ItemBarcodeDto
                {
                    Id = b.Id,
                    Barcode = b.Barcode,
                    UnitOfMeasureId = b.UnitOfMeasureId,
                    UnitOfMeasureName = b.UnitOfMeasure != null ? b.UnitOfMeasure.NameAr : null,
                    Description = b.Description
                }).ToList(),
                TotalQuantity = bal?.TotalQty ?? 0,
                TotalValue = bal?.TotalVal ?? 0,
                WarehouseBalances = warehouseBalancesList
                    .Where(wb => wb.ItemId == i.Id)
                    .Select(wb => new ItemBalanceDto
                    {
                        WarehouseId = wb.WarehouseId,
                        WarehouseName = wb.Warehouse?.NameAr ?? string.Empty,
                        Quantity = wb.Quantity,
                        ReservedQuantity = wb.ReservedQuantity,
                        AverageCost = wb.AverageCost,
                        TotalValue = wb.TotalValue
                    }).ToList()
            };
        }).ToList();

        return new PagedResult<ItemDto>(mappedItems, totalItems, request.PageNumber, request.PageSize);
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
            .Include(i => i.Barcodes)
                .ThenInclude(b => b.UnitOfMeasure)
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
            PrimaryUOMCode = item.PrimaryUOM.Code,
            PrimaryUOMName = item.PrimaryUOM.NameAr,
            SecondaryUOMId = item.SecondaryUOMId,
            SecondaryUOMCode = item.SecondaryUOM?.Code,
            SecondaryUOMName = item.SecondaryUOM?.NameAr,
            ConversionFactor = item.ConversionFactor,
            MinStock = item.MinStock,
            ReorderPoint = item.ReorderPoint,
            ReorderQuantity = item.ReorderQuantity,
            MaxStock = item.MaxStock,
            CostingMethod = item.CostingMethod,
            CurrentCost = item.CurrentCost,
            LastPurchaseCost = item.LastPurchaseCost,
            IsActive = item.IsActive,
            TrackInventory = item.TrackInventory,
            IsBatchTracked = item.IsBatchTracked,
            IsSerialTracked = item.IsSerialTracked,
            Barcodes = item.Barcodes.Select(b => new ItemBarcodeDto
            {
                Id = b.Id,
                Barcode = b.Barcode,
                UnitOfMeasureId = b.UnitOfMeasureId,
                UnitOfMeasureName = b.UnitOfMeasure != null ? b.UnitOfMeasure.NameAr : null,
                Description = b.Description
            }).ToList(),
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

public class GetAvailableSerialsQuery : IRequest<List<string>>
{
    public int ItemId { get; set; }
    public int WarehouseId { get; set; }
}

public class GetAvailableSerialsQueryHandler : IRequestHandler<GetAvailableSerialsQuery, List<string>>
{
    private readonly IERPDbContext _context;
    public GetAvailableSerialsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<string>> Handle(GetAvailableSerialsQuery request, CancellationToken cancellationToken)
    {
        return await _context.ItemSerials
            .AsNoTracking()
            .Where(s => s.ItemId == request.ItemId && s.WarehouseId == request.WarehouseId && s.Status == ItemSerialStatus.Available)
            .Select(s => s.SerialNumber)
            .ToListAsync(cancellationToken);
    }
}

public class GetItemBatchesQuery : IRequest<List<ItemBatchDetailDto>>
{
    public int? WarehouseId { get; set; }
    public int? ItemId { get; set; }
}

public class GetItemBatchesQueryHandler : IRequestHandler<GetItemBatchesQuery, List<ItemBatchDetailDto>>
{
    private readonly IERPDbContext _context;
    public GetItemBatchesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ItemBatchDetailDto>> Handle(GetItemBatchesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.ItemBatchBalances
            .AsNoTracking()
            .Include(b => b.ItemBatch).ThenInclude(ib => ib.Item)
            .Include(b => b.Warehouse)
            .Where(b => b.Quantity > 0)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == request.WarehouseId.Value);
        if (request.ItemId.HasValue)
            query = query.Where(b => b.ItemBatch.ItemId == request.ItemId.Value);

        return await query
            .OrderBy(b => b.ItemBatch.ExpiryDate)
            .Select(b => new ItemBatchDetailDto
            {
                BatchId = b.ItemBatchId,
                BatchNumber = b.ItemBatch.BatchNumber,
                ItemId = b.ItemBatch.ItemId,
                ItemCode = b.ItemBatch.Item.ItemCode,
                ItemName = b.ItemBatch.Item.NameAr,
                WarehouseId = b.WarehouseId,
                WarehouseName = b.Warehouse.NameAr,
                Quantity = b.Quantity,
                ReservedQuantity = b.ReservedQuantity,
                ManufactureDate = b.ItemBatch.ManufactureDate,
                ExpiryDate = b.ItemBatch.ExpiryDate,
                IsFrozen = b.ItemBatch.IsFrozen
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetItemSerialsQuery : IRequest<PagedResult<ItemSerialDetailDto>>
{
    public int? WarehouseId { get; set; }
    public int? ItemId { get; set; }
    public ItemSerialStatus? Status { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 10;
    public string? SortLabel { get; set; }
    public string? SortDirection { get; set; }
}

public class GetItemSerialsQueryHandler : IRequestHandler<GetItemSerialsQuery, PagedResult<ItemSerialDetailDto>>
{
    private readonly IERPDbContext _context;
    public GetItemSerialsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<ItemSerialDetailDto>> Handle(GetItemSerialsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.ItemSerials
            .AsNoTracking()
            .Include(s => s.Item)
            .Include(s => s.Warehouse)
            .Include(s => s.ItemBatch)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(s => s.WarehouseId == request.WarehouseId.Value);
        if (request.ItemId.HasValue)
            query = query.Where(s => s.ItemId == request.ItemId.Value);
        if (request.Status.HasValue)
            query = query.Where(s => s.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(s => s.SerialNumber.Contains(search) || s.Item.ItemCode.Contains(search) || s.Item.NameAr.Contains(search));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        query = query.OrderBy(s => s.SerialNumber);

        if (request.PageSize > 0)
        {
            query = query.Skip(request.PageNumber * request.PageSize).Take(request.PageSize);
        }

        var rawList = await query
            .Select(s => new
            {
                s.Id,
                s.SerialNumber,
                s.ItemId,
                ItemCode = s.Item.ItemCode,
                ItemName = s.Item.NameAr,
                WarehouseId = s.WarehouseId ?? 0,
                WarehouseName = s.Warehouse != null ? s.Warehouse.NameAr : null,
                s.Status,
                s.Cost,
                BatchNumber = s.ItemBatch != null ? s.ItemBatch.BatchNumber : null,
                s.WarrantyExpirationDate
            })
            .ToListAsync(cancellationToken);

        var list = rawList.Select(s => new ItemSerialDetailDto
        {
            SerialId = s.Id,
            SerialNumber = s.SerialNumber,
            ItemId = s.ItemId,
            ItemCode = s.ItemCode,
            ItemName = s.ItemName,
            WarehouseId = s.WarehouseId,
            WarehouseName = s.WarehouseName,
            Status = s.Status,
            StatusName = s.Status.ToString(),
            Cost = s.Cost,
            BatchNumber = s.BatchNumber,
            WarrantyExpirationDate = s.WarrantyExpirationDate
        }).ToList();

        return new PagedResult<ItemSerialDetailDto>(list, totalItems, request.PageNumber, request.PageSize);
    }
}
