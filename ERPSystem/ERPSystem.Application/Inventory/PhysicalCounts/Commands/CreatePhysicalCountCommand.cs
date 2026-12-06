using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.PhysicalCounts.Commands;

public class CreatePhysicalCountCommand : IRequest<int>
{
    public int WarehouseId { get; set; }
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public int? CategoryId { get; set; } // Optional filter to count specific category
    public string? Scope { get; set; } // "All" or "MovedOnly"
    public string? CreatedBy { get; set; }
}

public class CreatePhysicalCountCommandHandler : IRequestHandler<CreatePhysicalCountCommand, int>
{
    private readonly IERPDbContext _context;

    public CreatePhysicalCountCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreatePhysicalCountCommand request, CancellationToken cancellationToken)
    {
        var warehouse = await _context.Warehouses.FindAsync(new object[] { request.WarehouseId }, cancellationToken);
        if (warehouse == null)
            throw new Exception("المستودع المكتوب غير موجود.");

        // Determine scope: from request, or from SystemSettings, defaulting to "All"
        var scopeSetting = await _context.SystemSettings
            .Where(s => s.Key == "InventoryReconciliationScope")
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);
        var scope = !string.IsNullOrEmpty(request.Scope) ? request.Scope : (scopeSetting ?? "All");

        // Generate count number safely (e.g. PC-202607-0001)
        var monthPrefix = $"PC-{DateTime.Now:yyyyMM}-";
        var lastCount = await _context.PhysicalCounts
            .AsNoTracking()
            .Where(c => c.CountNumber.StartsWith(monthPrefix))
            .OrderByDescending(c => c.CountNumber)
            .Select(c => c.CountNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextSeq = 1;
        if (!string.IsNullOrEmpty(lastCount))
        {
            var seqPart = lastCount.Split('-')[^1];
            if (int.TryParse(seqPart, out var lastSeq))
                nextSeq = lastSeq + 1;
        }
        var countNumber = $"{monthPrefix}{nextSeq:D4}";

        var count = new PhysicalCount
        {
            CountNumber = countNumber,
            WarehouseId = request.WarehouseId,
            CountDate = DateTime.Now,
            Status = PhysicalCountStatus.Draft,
            Description = request.Description,
            Notes = request.Notes,
            CreatedBy = string.IsNullOrWhiteSpace(request.CreatedBy) ? "System" : request.CreatedBy,
            CreatedAt = DateTime.Now
        };

        var itemsQuery = _context.Items
            .AsNoTracking()
            .Where(i => i.IsActive && i.TrackInventory);

        if (request.CategoryId.HasValue)
        {
            itemsQuery = itemsQuery.Where(i => i.CategoryId == request.CategoryId.Value);
        }

        if (scope == "MovedOnly")
        {
            // Only items with existing balance or previous movements in this warehouse
            var movedItemIds = await _context.InventoryMovementLines
                .Where(l => l.InventoryMovement.WarehouseId == request.WarehouseId || l.InventoryMovement.DestinationWarehouseId == request.WarehouseId)
                .Select(l => l.ItemId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var balanceItemIds = await _context.ItemWarehouseBalances
                .Where(b => b.WarehouseId == request.WarehouseId && b.Quantity != 0)
                .Select(b => b.ItemId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var targetItemIds = movedItemIds.Union(balanceItemIds).ToHashSet();
            itemsQuery = itemsQuery.Where(i => targetItemIds.Contains(i.Id));
        }

        var targetItems = await itemsQuery.ToListAsync(cancellationToken);
        var targetIds = targetItems.Select(i => i.Id).ToList();

        var balances = await _context.ItemWarehouseBalances
            .AsNoTracking()
            .Where(b => b.WarehouseId == request.WarehouseId && targetIds.Contains(b.ItemId))
            .ToDictionaryAsync(b => b.ItemId, cancellationToken);

        foreach (var item in targetItems)
        {
            balances.TryGetValue(item.Id, out var bal);
            var systemQty = bal?.Quantity ?? 0m;
            var unitCost = (bal?.AverageCost > 0 ? bal.AverageCost : item.CurrentCost);

            if (item.IsBatchTracked)
            {
                var itemBatchIds = await _context.ItemBatches
                    .Where(b => b.ItemId == item.Id)
                    .Select(b => b.Id)
                    .ToListAsync(cancellationToken);

                var batchBalances = await _context.ItemBatchBalances
                    .Where(bb => bb.WarehouseId == request.WarehouseId && itemBatchIds.Contains(bb.ItemBatchId))
                    .ToListAsync(cancellationToken);

                if (batchBalances.Any())
                {
                    foreach (var bb in batchBalances)
                    {
                        count.Lines.Add(new PhysicalCountLine
                        {
                            ItemId = item.Id,
                            ItemBatchId = bb.ItemBatchId,
                            SystemQuantity = bb.Quantity,
                            CountedQuantity = bb.Quantity,
                            UnitCost = unitCost,
                            Notes = null
                        });
                    }
                    continue;
                }
            }

            count.Lines.Add(new PhysicalCountLine
            {
                ItemId = item.Id,
                SystemQuantity = systemQty,
                CountedQuantity = systemQty, // Default to system quantity
                UnitCost = unitCost,
                Notes = null
            });
        }

        _context.PhysicalCounts.Add(count);
        await _context.SaveChangesAsync(cancellationToken);

        return count.Id;
    }
}
