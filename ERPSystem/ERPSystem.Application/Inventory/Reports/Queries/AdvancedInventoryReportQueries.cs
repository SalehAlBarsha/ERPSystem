using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Reports.Queries;

// =================== Valuation Report ===================
public class ValuationReportItem
{
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal TotalQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TotalValue { get; set; }
    public string CostingMethod { get; set; } = "WeightedAverage";
}

public class GetInventoryValuationReportQuery : IRequest<List<ValuationReportItem>>
{
    public int? WarehouseId { get; set; }
    public int? CategoryId { get; set; }
}

public class GetInventoryValuationReportQueryHandler : IRequestHandler<GetInventoryValuationReportQuery, List<ValuationReportItem>>
{
    private readonly IERPDbContext _context;
    public GetInventoryValuationReportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ValuationReportItem>> Handle(GetInventoryValuationReportQuery request, CancellationToken cancellationToken)
    {
        var query = _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Item).ThenInclude(i => i.Category)
            .Where(b => b.Quantity > 0)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == request.WarehouseId);

        if (request.CategoryId.HasValue)
            query = query.Where(b => b.Item.CategoryId == request.CategoryId);

        return await query
            .GroupBy(b => new { b.ItemId, b.Item.ItemCode, b.Item.NameAr, CategoryName = b.Item.Category != null ? b.Item.Category.NameAr : "عام", b.Item.CostingMethod })
            .Select(g => new ValuationReportItem
            {
                ItemId = g.Key.ItemId,
                ItemCode = g.Key.ItemCode,
                ItemName = g.Key.NameAr,
                CategoryName = g.Key.CategoryName,
                TotalQuantity = g.Sum(b => b.Quantity),
                UnitCost = g.Sum(b => b.Quantity) > 0 ? g.Sum(b => b.TotalValue) / g.Sum(b => b.Quantity) : 0,
                TotalValue = g.Sum(b => b.TotalValue),
                CostingMethod = g.Key.CostingMethod.ToString()
            })
            .OrderBy(v => v.ItemCode)
            .ToListAsync(cancellationToken);
    }
}

// =================== Batch Expiry Report ===================
public class BatchExpiryReportItem
{
    public int BatchId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public DateTime ExpiryDate { get; set; }
    public int DaysRemaining { get; set; }
    public bool IsExpired { get; set; }
}

public class GetBatchExpiryReportQuery : IRequest<List<BatchExpiryReportItem>>
{
    public int DaysThreshold { get; set; } = 30; // Batches expiring in next X days
    public int? WarehouseId { get; set; }
}

public class GetBatchExpiryReportQueryHandler : IRequestHandler<GetBatchExpiryReportQuery, List<BatchExpiryReportItem>>
{
    private readonly IERPDbContext _context;
    public GetBatchExpiryReportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<BatchExpiryReportItem>> Handle(GetBatchExpiryReportQuery request, CancellationToken cancellationToken)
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

        return list.Select(b => new BatchExpiryReportItem
        {
            BatchId = b.ItemBatchId,
            BatchNumber = b.ItemBatch.BatchNumber,
            ItemId = b.ItemBatch.ItemId,
            ItemCode = b.ItemBatch.Item.ItemCode,
            ItemName = b.ItemBatch.Item.NameAr,
            WarehouseName = b.Warehouse.NameAr,
            Quantity = b.Quantity,
            ExpiryDate = b.ItemBatch.ExpiryDate!.Value,
            DaysRemaining = (int)(b.ItemBatch.ExpiryDate!.Value.Date - DateTime.Now.Date).TotalDays,
            IsExpired = b.ItemBatch.ExpiryDate!.Value.Date < DateTime.Now.Date
        })
        .OrderBy(b => b.DaysRemaining)
        .ToList();
    }
}

// =================== Reserved Stock Details Report ===================
public class ReservedStockDetailItem
{
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public decimal TotalQuantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal AvailableQuantity => TotalQuantity - ReservedQuantity;
}

public class GetReservedStockDetailsQuery : IRequest<List<ReservedStockDetailItem>>
{
    public int? WarehouseId { get; set; }
}

public class GetReservedStockDetailsQueryHandler : IRequestHandler<GetReservedStockDetailsQuery, List<ReservedStockDetailItem>>
{
    private readonly IERPDbContext _context;
    public GetReservedStockDetailsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ReservedStockDetailItem>> Handle(GetReservedStockDetailsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Item)
            .Include(b => b.Warehouse)
            .Where(b => b.ReservedQuantity > 0)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == request.WarehouseId);

        return await query.Select(b => new ReservedStockDetailItem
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
