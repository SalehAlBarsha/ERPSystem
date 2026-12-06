using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Reports.Queries;

// =================== Stock Balance Report ===================
public class StockBalanceReportItem
{
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string UOMName { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal AvailableQuantity => Quantity - ReservedQuantity;
    public decimal AverageCost { get; set; }
    public decimal TotalValue { get; set; }
}

public class GetStockBalanceReportQuery : IRequest<List<StockBalanceReportItem>>
{
    public int? WarehouseId { get; set; }
    public int? CategoryId { get; set; }
    public int? ItemId { get; set; }
}

public class GetStockBalanceReportQueryHandler : IRequestHandler<GetStockBalanceReportQuery, List<StockBalanceReportItem>>
{
    private readonly IERPDbContext _context;
    public GetStockBalanceReportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<StockBalanceReportItem>> Handle(GetStockBalanceReportQuery request, CancellationToken cancellationToken)
    {
        var query = _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Item).ThenInclude(i => i.PrimaryUOM)
            .Include(b => b.Item).ThenInclude(i => i.Category)
            .Include(b => b.Warehouse)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(b => b.WarehouseId == request.WarehouseId);
        if (request.CategoryId.HasValue)
            query = query.Where(b => b.Item.CategoryId == request.CategoryId);
        if (request.ItemId.HasValue)
            query = query.Where(b => b.ItemId == request.ItemId);

        return await query
            .Where(b => b.Quantity != 0)
            .OrderBy(b => b.Item.ItemCode)
            .Select(b => new StockBalanceReportItem
            {
                ItemId = b.ItemId,
                ItemCode = b.Item.ItemCode,
                ItemName = b.Item.NameAr,
                UOMName = b.Item.PrimaryUOM.NameAr,
                CategoryName = b.Item.Category != null ? b.Item.Category.NameAr : null,
                WarehouseId = b.WarehouseId,
                WarehouseName = b.Warehouse.NameAr,
                Quantity = b.Quantity,
                ReservedQuantity = b.ReservedQuantity,
                AverageCost = b.AverageCost,
                TotalValue = b.TotalValue
            })
            .ToListAsync(cancellationToken);
    }
}

// =================== Item Movement Report ===================
public class ItemMovementReportItem
{
    public DateTime MovementDate { get; set; }
    public string MovementNumber { get; set; } = string.Empty;
    public string MovementTypeName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public decimal InQuantity { get; set; }
    public decimal OutQuantity { get; set; }
    public decimal RunningBalance { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TotalCost { get; set; }
    public string? Description { get; set; }
}

public class GetItemMovementReportQuery : IRequest<List<ItemMovementReportItem>>
{
    public int ItemId { get; set; }
    public int? WarehouseId { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
}

public class GetItemMovementReportQueryHandler : IRequestHandler<GetItemMovementReportQuery, List<ItemMovementReportItem>>
{
    private readonly IERPDbContext _context;
    public GetItemMovementReportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ItemMovementReportItem>> Handle(GetItemMovementReportQuery request, CancellationToken cancellationToken)
    {
        var inTypes = new[] { Domain.Inventory.Enums.MovementType.GoodsReceipt, Domain.Inventory.Enums.MovementType.StockAddition,
            Domain.Inventory.Enums.MovementType.SalesReturn, Domain.Inventory.Enums.MovementType.OverageAdjustment, Domain.Inventory.Enums.MovementType.OpeningBalance };

        var fromDate = request.FromDate != default ? request.FromDate.Date : DateTime.Today.AddMonths(-1);
        var toDate = request.ToDate != default ? request.ToDate.Date.AddDays(1).AddTicks(-1) : DateTime.Today.AddDays(1).AddTicks(-1);

        var baseQuery = _context.InventoryMovementLines
            .AsNoTracking()
            .Include(l => l.InventoryMovement).ThenInclude(m => m.Warehouse)
            .Include(l => l.InventoryMovement).ThenInclude(m => m.DestinationWarehouse)
            .Where(l => l.ItemId == request.ItemId)
            .Where(l => l.InventoryMovement.Status == Domain.Inventory.Enums.MovementStatus.Approved || l.InventoryMovement.Status == Domain.Inventory.Enums.MovementStatus.Posted);

        if (request.WarehouseId.HasValue)
            baseQuery = baseQuery.Where(l => l.InventoryMovement.WarehouseId == request.WarehouseId || l.InventoryMovement.DestinationWarehouseId == request.WarehouseId);

        // Compute opening balance prior to fromDate
        var priorLines = await baseQuery
            .Where(l => l.InventoryMovement.MovementDate < fromDate)
            .Select(l => new
            {
                l.InventoryMovement.MovementType,
                l.InventoryMovement.WarehouseId,
                l.InventoryMovement.DestinationWarehouseId,
                l.Quantity,
                l.IsShortage
            })
            .ToListAsync(cancellationToken);

        decimal runningBalance = 0m;
        foreach (var pl in priorLines)
        {
            if (pl.MovementType == Domain.Inventory.Enums.MovementType.StockTransfer)
            {
                if (request.WarehouseId.HasValue)
                {
                    if (pl.DestinationWarehouseId == request.WarehouseId.Value) runningBalance += pl.Quantity;
                    if (pl.WarehouseId == request.WarehouseId.Value) runningBalance -= pl.Quantity;
                }
                // All-warehouses transfer nets to zero
            }
            else
            {
                bool isIn = inTypes.Contains(pl.MovementType) || (pl.MovementType == Domain.Inventory.Enums.MovementType.StockAdjustment && !pl.IsShortage);
                runningBalance += isIn ? pl.Quantity : -pl.Quantity;
            }
        }

        var list = await baseQuery
            .Where(l => l.InventoryMovement.MovementDate >= fromDate && l.InventoryMovement.MovementDate <= toDate)
            .OrderBy(l => l.InventoryMovement.MovementDate)
            .ThenBy(l => l.InventoryMovement.Id)
            .ThenBy(l => l.LineOrder)
            .ThenBy(l => l.Id)
            .ToListAsync(cancellationToken);

        var result = new List<ItemMovementReportItem>();

        foreach (var l in list)
        {
            var type = l.InventoryMovement.MovementType;
            var typeName = type switch
            {
                Domain.Inventory.Enums.MovementType.GoodsReceipt => "إذن استلام مخزني",
                Domain.Inventory.Enums.MovementType.GoodsIssue => "إذن صرف مخزني",
                Domain.Inventory.Enums.MovementType.StockTransfer => "تحويل مخزني",
                Domain.Inventory.Enums.MovementType.ShortageAdjustment => "تسوية عجز مخزني",
                Domain.Inventory.Enums.MovementType.OverageAdjustment => "تسوية زيادة مخزنية",
                Domain.Inventory.Enums.MovementType.StockAdjustment => l.IsShortage ? "تسوية جردية (عجز)" : "تسوية جردية (فائض)",
                Domain.Inventory.Enums.MovementType.StockAddition => "إضافة مخزنية",
                Domain.Inventory.Enums.MovementType.PurchaseReturn => "مرتجع مشتريات",
                Domain.Inventory.Enums.MovementType.SalesReturn => "مرتجع مبيعات",
                Domain.Inventory.Enums.MovementType.OpeningBalance => "رصيد افتتاحي",
                _ => type.ToString()
            };

            var whName = l.InventoryMovement.Warehouse?.NameAr ?? "";
            if (type == Domain.Inventory.Enums.MovementType.StockTransfer && l.InventoryMovement.DestinationWarehouse != null)
            {
                whName = $"{l.InventoryMovement.Warehouse?.NameAr} ← {l.InventoryMovement.DestinationWarehouse.NameAr}";
            }

            if (type == Domain.Inventory.Enums.MovementType.StockTransfer && !request.WarehouseId.HasValue)
            {
                // All-warehouses view: emit both Out (source) and In (destination) so company balance stays accurate
                runningBalance -= l.Quantity;
                result.Add(new ItemMovementReportItem
                {
                    MovementDate = l.InventoryMovement.MovementDate,
                    MovementNumber = l.InventoryMovement.MovementNumber,
                    MovementTypeName = "تحويل مخزني (صادر)",
                    WarehouseName = l.InventoryMovement.Warehouse?.NameAr ?? "",
                    InQuantity = 0,
                    OutQuantity = l.Quantity,
                    RunningBalance = runningBalance,
                    UnitCost = l.UnitCost,
                    TotalCost = l.TotalCost,
                    Description = l.InventoryMovement.Description
                });

                runningBalance += l.Quantity;
                result.Add(new ItemMovementReportItem
                {
                    MovementDate = l.InventoryMovement.MovementDate,
                    MovementNumber = l.InventoryMovement.MovementNumber,
                    MovementTypeName = "تحويل مخزني (وارد)",
                    WarehouseName = l.InventoryMovement.DestinationWarehouse?.NameAr ?? "",
                    InQuantity = l.Quantity,
                    OutQuantity = 0,
                    RunningBalance = runningBalance,
                    UnitCost = l.UnitCost,
                    TotalCost = l.TotalCost,
                    Description = l.InventoryMovement.Description
                });
                continue;
            }

            var isTransferIn = type == Domain.Inventory.Enums.MovementType.StockTransfer && request.WarehouseId.HasValue && l.InventoryMovement.DestinationWarehouseId == request.WarehouseId;
            var isIn = inTypes.Contains(type) || isTransferIn || (type == Domain.Inventory.Enums.MovementType.StockAdjustment && !l.IsShortage);

            decimal inQty = isIn ? l.Quantity : 0;
            decimal outQty = !isIn ? l.Quantity : 0;
            runningBalance += inQty - outQty;

            result.Add(new ItemMovementReportItem
            {
                MovementDate = l.InventoryMovement.MovementDate,
                MovementNumber = l.InventoryMovement.MovementNumber,
                MovementTypeName = typeName,
                WarehouseName = whName,
                InQuantity = inQty,
                OutQuantity = outQty,
                RunningBalance = runningBalance,
                UnitCost = l.UnitCost,
                TotalCost = l.TotalCost,
                Description = l.InventoryMovement.Description
            });
        }

        return result;
    }
}

// =================== Reorder Point Report ===================
public class ReorderPointReportItem
{
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal MinStock { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    public decimal CurrentStock { get; set; }
    public decimal AvailableStock { get; set; }
    public decimal Deficit { get; set; }
}

public class GetReorderPointReportQuery : IRequest<List<ReorderPointReportItem>>
{
    public int? WarehouseId { get; set; }
}

public class GetReorderPointReportQueryHandler : IRequestHandler<GetReorderPointReportQuery, List<ReorderPointReportItem>>
{
    private readonly IERPDbContext _context;
    public GetReorderPointReportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ReorderPointReportItem>> Handle(GetReorderPointReportQuery request, CancellationToken cancellationToken)
    {
        var items = await _context.Items
            .AsNoTracking()
            .Where(i => i.IsActive && i.TrackInventory && i.ReorderPoint > 0)
            .ToListAsync(cancellationToken);

        var balQuery = _context.ItemWarehouseBalances.AsNoTracking().AsQueryable();
        if (request.WarehouseId.HasValue)
            balQuery = balQuery.Where(b => b.WarehouseId == request.WarehouseId.Value);

        var balances = await balQuery
            .GroupBy(b => b.ItemId)
            .Select(g => new
            {
                ItemId = g.Key,
                TotalQty = g.Sum(b => b.Quantity),
                TotalReserved = g.Sum(b => b.ReservedQuantity)
            })
            .ToListAsync(cancellationToken);

        var balanceDict = balances.ToDictionary(b => b.ItemId);

        return items
            .Select(i =>
            {
                balanceDict.TryGetValue(i.Id, out var bal);
                var currentStock = bal?.TotalQty ?? 0m;
                var availableStock = currentStock - (bal?.TotalReserved ?? 0m);
                return new ReorderPointReportItem
                {
                    ItemId = i.Id,
                    ItemCode = i.ItemCode,
                    ItemName = i.NameAr,
                    MinStock = i.MinStock,
                    ReorderPoint = i.ReorderPoint,
                    ReorderQuantity = i.ReorderQuantity,
                    CurrentStock = currentStock,
                    AvailableStock = availableStock,
                    Deficit = i.ReorderPoint - availableStock
                };
            })
            .Where(r => r.AvailableStock <= r.ReorderPoint)
            .OrderByDescending(r => r.Deficit)
            .ToList();
    }
}

// =================== Slow Moving Items Report ===================
public class SlowMovingReportItem
{
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal CurrentStock { get; set; }
    public decimal TotalValue { get; set; }
    public DateTime? LastMovementDate { get; set; }
    public int DaysSinceLastMovement { get; set; }
}

public class GetSlowMovingItemsReportQuery : IRequest<List<SlowMovingReportItem>>
{
    public int DaysThreshold { get; set; } = 90;
    public int? WarehouseId { get; set; }
}

public class GetSlowMovingItemsReportQueryHandler : IRequestHandler<GetSlowMovingItemsReportQuery, List<SlowMovingReportItem>>
{
    private readonly IERPDbContext _context;
    public GetSlowMovingItemsReportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SlowMovingReportItem>> Handle(GetSlowMovingItemsReportQuery request, CancellationToken cancellationToken)
    {
        var cutoffDate = DateTime.Today.AddDays(-request.DaysThreshold);

        var balQuery = _context.ItemWarehouseBalances
            .AsNoTracking()
            .Where(b => b.Quantity > 0);
        if (request.WarehouseId.HasValue)
            balQuery = balQuery.Where(b => b.WarehouseId == request.WarehouseId.Value);

        var itemsWithStock = await balQuery
            .GroupBy(b => b.ItemId)
            .Select(g => new { ItemId = g.Key, TotalQty = g.Sum(b => b.Quantity), TotalVal = g.Sum(b => b.TotalValue) })
            .ToListAsync(cancellationToken);

        var movQuery = _context.InventoryMovementLines
            .AsNoTracking()
            .Where(l => l.InventoryMovement.Status == Domain.Inventory.Enums.MovementStatus.Approved || l.InventoryMovement.Status == Domain.Inventory.Enums.MovementStatus.Posted);
        if (request.WarehouseId.HasValue)
            movQuery = movQuery.Where(l => l.InventoryMovement.WarehouseId == request.WarehouseId.Value || l.InventoryMovement.DestinationWarehouseId == request.WarehouseId.Value);

        // Track last outgoing movement (sales/issue/shortage/transfer out) as well as earliest incoming date
        var movDates = await movQuery
            .Select(l => new
            {
                l.ItemId,
                l.InventoryMovement.MovementDate,
                l.InventoryMovement.MovementType,
                l.InventoryMovement.WarehouseId,
                l.IsShortage
            })
            .ToListAsync(cancellationToken);

        var lastOutgoingDict = movDates
            .Where(m => m.MovementType is Domain.Inventory.Enums.MovementType.GoodsIssue
                        or Domain.Inventory.Enums.MovementType.PurchaseReturn
                        or Domain.Inventory.Enums.MovementType.ShortageAdjustment
                    || (m.MovementType == Domain.Inventory.Enums.MovementType.StockAdjustment && m.IsShortage)
                    || (m.MovementType == Domain.Inventory.Enums.MovementType.StockTransfer && (!request.WarehouseId.HasValue || m.WarehouseId == request.WarehouseId.Value)))
            .GroupBy(m => m.ItemId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.MovementDate));

        var firstReceiptDict = movDates
            .GroupBy(m => m.ItemId)
            .ToDictionary(g => g.Key, g => g.Min(x => x.MovementDate));

        var itemIds = itemsWithStock.Where(i =>
        {
            if (lastOutgoingDict.TryGetValue(i.ItemId, out var lastOut))
                return lastOut < cutoffDate;
            // Never issued: flag only if it has been in stock longer than threshold
            return !firstReceiptDict.TryGetValue(i.ItemId, out var firstIn) || firstIn < cutoffDate;
        }).Select(i => i.ItemId).ToList();

        var items = await _context.Items.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);

        return itemsWithStock
            .Where(i => itemIds.Contains(i.ItemId) && items.ContainsKey(i.ItemId))
            .Select(i =>
            {
                DateTime? refDate = lastOutgoingDict.TryGetValue(i.ItemId, out var lastOut)
                    ? lastOut
                    : (firstReceiptDict.TryGetValue(i.ItemId, out var firstIn) ? firstIn : null);

                int days = refDate.HasValue ? Math.Max(0, (int)(DateTime.Today - refDate.Value.Date).TotalDays) : 999;

                return new SlowMovingReportItem
                {
                    ItemId = i.ItemId,
                    ItemCode = items[i.ItemId].ItemCode,
                    ItemName = items[i.ItemId].NameAr,
                    CurrentStock = i.TotalQty,
                    TotalValue = i.TotalVal,
                    LastMovementDate = lastOutgoingDict.TryGetValue(i.ItemId, out var lo) ? lo : null,
                    DaysSinceLastMovement = days
                };
            })
            .OrderByDescending(r => r.DaysSinceLastMovement)
            .ToList();
    }
}
