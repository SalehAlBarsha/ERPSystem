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

        // Generate count number (e.g. PC-202607-0001)
        var countSeq = await _context.PhysicalCounts.CountAsync(cancellationToken) + 1;
        var countNumber = $"PC-{DateTime.Now:yyyyMM}-{countSeq:D4}";

        var count = new PhysicalCount
        {
            CountNumber = countNumber,
            WarehouseId = request.WarehouseId,
            CountDate = DateTime.Now,
            Status = PhysicalCountStatus.Draft,
            Description = request.Description,
            Notes = request.Notes,
            CreatedBy = "System",
            CreatedAt = DateTime.Now
        };

        // Pre-populate lines from current system balances
        var balancesQuery = _context.ItemWarehouseBalances
            .AsNoTracking()
            .Include(b => b.Item)
            .Where(b => b.WarehouseId == request.WarehouseId && b.Item.IsActive && b.Item.TrackInventory)
            .AsQueryable();

        if (request.CategoryId.HasValue)
        {
            balancesQuery = balancesQuery.Where(b => b.Item.CategoryId == request.CategoryId.Value);
        }

        var balances = await balancesQuery.ToListAsync(cancellationToken);

        foreach (var bal in balances)
        {
            if (bal.Item.IsBatchTracked)
            {
                var itemBatchIds = await _context.ItemBatches
                    .Where(b => b.ItemId == bal.ItemId)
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
                            ItemId = bal.ItemId,
                            ItemBatchId = bb.ItemBatchId,
                            SystemQuantity = bb.Quantity,
                            CountedQuantity = bb.Quantity,
                            UnitCost = bal.AverageCost > 0 ? bal.AverageCost : bal.Item.CurrentCost,
                            Notes = null
                        });
                    }
                    continue;
                }
            }

            count.Lines.Add(new PhysicalCountLine
            {
                ItemId = bal.ItemId,
                SystemQuantity = bal.Quantity,
                CountedQuantity = bal.Quantity, // Default to system quantity
                UnitCost = bal.AverageCost > 0 ? bal.AverageCost : bal.Item.CurrentCost,
                Notes = null
            });
        }

        _context.PhysicalCounts.Add(count);
        await _context.SaveChangesAsync(cancellationToken);

        return count.Id;
    }
}
