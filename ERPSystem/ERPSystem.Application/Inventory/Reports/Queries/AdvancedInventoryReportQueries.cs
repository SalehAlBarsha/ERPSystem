using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Reports.Queries;

// =================== Valuation Report ===================
public class InventoryValuationReportItemDto
{
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public string UOMName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal AverageCost { get; set; }
    public decimal TotalValuation { get; set; }
    public string CostingMethod { get; set; } = "WeightedAverage";
}

public class GetInventoryValuationReportQuery : IRequest<List<InventoryValuationReportItemDto>>
{
    public int? WarehouseId { get; set; }
    public int? CategoryId { get; set; }
}

public class GetInventoryValuationReportQueryHandler : IRequestHandler<GetInventoryValuationReportQuery, List<InventoryValuationReportItemDto>>
{
    private readonly IERPDbContext _context;
    public GetInventoryValuationReportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<InventoryValuationReportItemDto>> Handle(GetInventoryValuationReportQuery request, CancellationToken cancellationToken)
    {
        var query = _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Item).ThenInclude(i => i.Category)
            .Include(b => b.Item).ThenInclude(i => i.PrimaryUOM)
            .Include(b => b.Warehouse)
            .Where(b => b.Quantity > 0)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == request.WarehouseId);

        if (request.CategoryId.HasValue)
            query = query.Where(b => b.Item.CategoryId == request.CategoryId);

        var rawData = await query.Select(b => new
        {
            b.ItemId,
            ItemCode = b.Item != null ? b.Item.ItemCode : "",
            ItemName = b.Item != null ? b.Item.NameAr : "",
            CategoryName = b.Item != null && b.Item.Category != null ? b.Item.Category.NameAr : "-",
            WarehouseName = b.Warehouse != null ? b.Warehouse.NameAr : "-",
            UOMName = b.Item != null && b.Item.PrimaryUOM != null ? b.Item.PrimaryUOM.NameAr : "-",
            b.Quantity,
            b.AverageCost,
            ItemCurrentCost = b.Item != null ? b.Item.CurrentCost : 0,
            b.TotalValue,
            CostingMethod = b.Item != null ? b.Item.CostingMethod : CostingMethod.WeightedAverage
        })
        .OrderBy(v => v.ItemCode)
        .ToListAsync(cancellationToken);

        return rawData.Select(b => new InventoryValuationReportItemDto
        {
            ItemId = b.ItemId,
            ItemCode = b.ItemCode,
            ItemName = b.ItemName,
            CategoryName = b.CategoryName,
            WarehouseName = b.WarehouseName,
            UOMName = b.UOMName,
            Quantity = b.Quantity,
            AverageCost = b.AverageCost > 0 ? b.AverageCost : b.ItemCurrentCost,
            TotalValuation = b.TotalValue > 0 ? b.TotalValue : (b.Quantity * (b.AverageCost > 0 ? b.AverageCost : b.ItemCurrentCost)),
            CostingMethod = b.CostingMethod.ToString()
        }).ToList();
    }
}

// =================== Batch Expiry Report ===================
public class BatchExpiryReportItemDto
{
    public int BatchId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public int? DaysUntilExpiry { get; set; }
    public bool IsFrozen { get; set; }
}

public class GetBatchExpiryReportQuery : IRequest<List<BatchExpiryReportItemDto>>
{
    public int DaysThreshold { get; set; } = 30;
    public int? WarehouseId { get; set; }
}

public class GetBatchExpiryReportQueryHandler : IRequestHandler<GetBatchExpiryReportQuery, List<BatchExpiryReportItemDto>>
{
    private readonly IERPDbContext _context;
    public GetBatchExpiryReportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<BatchExpiryReportItemDto>> Handle(GetBatchExpiryReportQuery request, CancellationToken cancellationToken)
    {
        var targetDate = DateTime.Now.AddDays(request.DaysThreshold);

        var query = _context.ItemBatchBalances
            .AsNoTracking()
            .Include(b => b.ItemBatch).ThenInclude(b => b.Item)
            .Include(b => b.Warehouse)
            .Where(b => b.Quantity > 0 && b.ItemBatch.ExpiryDate.HasValue && b.ItemBatch.ExpiryDate.Value <= targetDate)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == request.WarehouseId);

        var list = await query.ToListAsync(cancellationToken);

        return list.Select(b => new BatchExpiryReportItemDto
        {
            BatchId = b.ItemBatchId,
            BatchNumber = b.ItemBatch.BatchNumber,
            ItemId = b.ItemBatch.ItemId,
            ItemCode = b.ItemBatch.Item.ItemCode,
            ItemName = b.ItemBatch.Item.NameAr,
            WarehouseName = b.Warehouse.NameAr,
            Quantity = b.Quantity,
            ExpiryDate = b.ItemBatch.ExpiryDate,
            DaysUntilExpiry = b.ItemBatch.ExpiryDate.HasValue ? (int)(b.ItemBatch.ExpiryDate.Value.Date - DateTime.Now.Date).TotalDays : null,
            IsFrozen = b.ItemBatch.IsFrozen
        })
        .OrderBy(b => b.DaysUntilExpiry)
        .ToList();
    }
}

// =================== Reserved Stock Details Report ===================
public class ReservedStockDetailDto
{
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public decimal TotalQuantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal AvailableQuantity => TotalQuantity - ReservedQuantity;
}

public class GetReservedStockDetailsQuery : IRequest<List<ReservedStockDetailDto>>
{
    public int? WarehouseId { get; set; }
}

public class GetReservedStockDetailsQueryHandler : IRequestHandler<GetReservedStockDetailsQuery, List<ReservedStockDetailDto>>
{
    private readonly IERPDbContext _context;
    public GetReservedStockDetailsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ReservedStockDetailDto>> Handle(GetReservedStockDetailsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Item)
            .Include(b => b.Warehouse)
            .Where(b => b.ReservedQuantity > 0)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == request.WarehouseId);

        return await query.Select(b => new ReservedStockDetailDto
        {
            ItemId = b.ItemId,
            ItemCode = b.Item.ItemCode,
            ItemName = b.Item.NameAr,
            WarehouseName = b.Warehouse.NameAr,
            TotalQuantity = b.Quantity,
            ReservedQuantity = b.ReservedQuantity
        })
        .OrderByDescending(r => r.ReservedQuantity)
        .ToListAsync(cancellationToken);
    }
}
