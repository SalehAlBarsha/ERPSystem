using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Items.DTOs;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Items.Queries;

using ERPSystem.Application.Common.Models;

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
                PrimaryUOMCode = i.PrimaryUOM.Code,
                PrimaryUOMName = i.PrimaryUOM.NameAr,
                SecondaryUOMId = i.SecondaryUOMId,
                SecondaryUOMCode = i.SecondaryUOM?.Code,
                SecondaryUOMName = i.SecondaryUOM?.NameAr,
                ConversionFactor = i.ConversionFactor,
                ReorderPoint = i.ReorderPoint,
                ReorderQuantity = i.ReorderQuantity,
                MaxStock = i.MaxStock,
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
                TotalValue = bal?.TotalVal ?? 0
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
            .Where(b => itemIds.Contains(b.ItemId))
            .ToListAsync(cancellationToken);

        var balanceLookup = warehouseBalancesList
            .GroupBy(b => b.ItemId)
            .ToDictionary(
                g => g.Key,
                g => new { TotalQty = g.Sum(b => b.Quantity), TotalVal = g.Sum(b => b.TotalValue) }
            );

        // Fetch warehouse specific average cost if WarehouseId is requested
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
                ReorderPoint = i.ReorderPoint,
                ReorderQuantity = i.ReorderQuantity,
                MaxStock = i.MaxStock,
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
            ReorderPoint = item.ReorderPoint,
            ReorderQuantity = item.ReorderQuantity,
            MaxStock = item.MaxStock,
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

public class ItemBatchDetailDto
{
    public int Id { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public bool IsActive { get; set; }
    public bool IsFrozen { get; set; }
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
            .Include(b => b.ItemBatch).ThenInclude(b => b.Item)
            .Include(b => b.Warehouse)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == request.WarehouseId);

        if (request.ItemId.HasValue)
            query = query.Where(b => b.ItemBatch.ItemId == request.ItemId);

        return await query
            .OrderBy(b => b.ItemBatch.ExpiryDate)
            .Select(b => new ItemBatchDetailDto
            {
                Id = b.ItemBatch.Id,
                BatchNumber = b.ItemBatch.BatchNumber,
                ItemId = b.ItemBatch.ItemId,
                ItemCode = b.ItemBatch.Item.ItemCode,
                ItemName = b.ItemBatch.Item.NameAr,
                WarehouseName = b.Warehouse.NameAr,
                Quantity = b.Quantity,
                ManufactureDate = b.ItemBatch.ManufactureDate,
                ExpiryDate = b.ItemBatch.ExpiryDate,
                IsActive = b.ItemBatch.IsActive,
                IsFrozen = b.ItemBatch.IsFrozen
            })
            .ToListAsync(cancellationToken);
    }
}

public class ItemSerialDetailDto
{
    public int Id { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public int? WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal Cost { get; set; }
    public string? BatchNumber { get; set; }
    public DateTime? WarrantyExpirationDate { get; set; }
}

public class GetItemSerialsQuery : IRequest<PagedResult<ItemSerialDetailDto>>
{
    public int? WarehouseId { get; set; }
    public int? ItemId { get; set; }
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
            query = query.Where(s => s.WarehouseId == request.WarehouseId);

        if (request.ItemId.HasValue)
            query = query.Where(s => s.ItemId == request.ItemId);

        if (!string.IsNullOrWhiteSpace(request.Search))
            query = query.Where(s => s.SerialNumber.Contains(request.Search) || s.Item.ItemCode.Contains(request.Search) || s.Item.NameAr.Contains(request.Search));

        var totalItems = await query.CountAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.SortLabel))
        {
            query = request.SortLabel switch
            {
                "SerialNumber" => request.SortDirection == "Descending" ? query.OrderByDescending(s => s.SerialNumber) : query.OrderBy(s => s.SerialNumber),
                "ItemCode" => request.SortDirection == "Descending" ? query.OrderByDescending(s => s.Item.ItemCode) : query.OrderBy(s => s.Item.ItemCode),
                "ItemName" => request.SortDirection == "Descending" ? query.OrderByDescending(s => s.Item.NameAr) : query.OrderBy(s => s.Item.NameAr),
                "WarehouseName" => request.SortDirection == "Descending" ? query.OrderByDescending(s => s.Warehouse != null ? s.Warehouse.NameAr : "") : query.OrderBy(s => s.Warehouse != null ? s.Warehouse.NameAr : ""),
                "Cost" => request.SortDirection == "Descending" ? query.OrderByDescending(s => s.Cost) : query.OrderBy(s => s.Cost),
                "Status" => request.SortDirection == "Descending" ? query.OrderByDescending(s => s.Status) : query.OrderBy(s => s.Status),
                _ => request.SortDirection == "Descending" ? query.OrderByDescending(s => s.SerialNumber) : query.OrderBy(s => s.SerialNumber)
            };
        }
        else
        {
            query = query.OrderBy(s => s.SerialNumber);
        }

        var itemsQuery = query;
        if (request.PageSize > 0)
        {
            itemsQuery = itemsQuery.Skip(request.PageNumber * request.PageSize).Take(request.PageSize);
        }

        var mapped = await itemsQuery.Select(s => new ItemSerialDetailDto
        {
            Id = s.Id,
            SerialNumber = s.SerialNumber,
            ItemId = s.ItemId,
            ItemCode = s.Item.ItemCode,
            ItemName = s.Item.NameAr,
            WarehouseId = s.WarehouseId,
            WarehouseName = s.Warehouse != null ? s.Warehouse.NameAr : null,
            Status = s.Status.ToString(),
            Cost = s.Cost,
            BatchNumber = s.ItemBatch != null ? s.ItemBatch.BatchNumber : null,
            WarrantyExpirationDate = s.WarrantyExpirationDate
        }).ToListAsync(cancellationToken);

        return new PagedResult<ItemSerialDetailDto>(mapped, totalItems, request.PageNumber, request.PageSize);
    }
}
