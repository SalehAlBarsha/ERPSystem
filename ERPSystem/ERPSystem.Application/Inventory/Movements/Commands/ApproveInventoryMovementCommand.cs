using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Movements.Commands;

public class ApproveInventoryMovementCommand : IRequest<bool>
{
    public int Id { get; set; }
    public bool PostJournalEntry { get; set; }
}

public class ApproveInventoryMovementCommandHandler : IRequestHandler<ApproveInventoryMovementCommand, bool>
{
    private readonly IERPDbContext _context;
    public ApproveInventoryMovementCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(ApproveInventoryMovementCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
                .ThenInclude(l => l.SerialLinks)
                    .ThenInclude(s => s.ItemSerial)
            .Include(m => m.Lines)
                .ThenInclude(l => l.ItemBatch)
            .Include(m => m.Warehouse)
            .Include(m => m.DestinationWarehouse)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status != MovementStatus.Draft)
            throw new Exception("يمكن اعتماد المسودات فقط.");

        // Transfers use Accept/Reject flow, not Approve
        if (movement.MovementType == MovementType.StockTransfer)
            throw new Exception("التحويلات تستخدم نظام القبول/الرفض وليس الاعتماد.");

        // Update balances
        await UpdateBalances(movement, cancellationToken);

        // Update Purchase Order received quantities if linked
        if (movement.MovementType == MovementType.GoodsReceipt && movement.PurchaseOrderId.HasValue)
        {
            var po = await _context.PurchaseOrders
                .Include(p => p.Lines)
                .FirstOrDefaultAsync(p => p.Id == movement.PurchaseOrderId.Value, cancellationToken);
            if (po != null)
            {
                foreach (var line in movement.Lines)
                {
                    var poLine = po.Lines.FirstOrDefault(l => l.ItemId == line.ItemId);
                    if (poLine != null)
                    {
                        poLine.ReceivedQuantity += line.Quantity;
                    }
                }

                // Recalculate PO Status based on received quantities
                if (po.Lines.All(l => l.ReceivedQuantity >= l.Quantity))
                {
                    po.Status = PurchaseOrderStatus.FullyReceived;
                }
                else if (po.Lines.Any(l => l.ReceivedQuantity > 0))
                {
                    po.Status = PurchaseOrderStatus.PartiallyReceived;
                }
                else
                {
                    po.Status = PurchaseOrderStatus.Approved;
                }
            }
        }

        movement.Status = MovementStatus.Approved;
        movement.ApprovedAt = DateTime.UtcNow;
        movement.ApprovedBy = "System"; // Will be replaced by current user from auth context

        // Optionally create journal entry
        if (request.PostJournalEntry)
        {
            await InventoryJournalEntryHelper.CreateJournalEntry(_context, movement, cancellationToken);
            movement.Status = MovementStatus.Posted;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task UpdateBalances(InventoryMovement movement, CancellationToken cancellationToken)
    {
        foreach (var line in movement.Lines)
        {
            var isIncoming = movement.MovementType is MovementType.GoodsReceipt or MovementType.StockAddition
                or MovementType.SalesReturn or MovementType.OverageAdjustment or MovementType.OpeningBalance;

            var isOutgoing = movement.MovementType is MovementType.GoodsIssue
                or MovementType.PurchaseReturn or MovementType.ShortageAdjustment;

            var item = await _context.Items.FindAsync(new object[] { line.ItemId }, cancellationToken)
                ?? throw new Exception("الصنف غير موجود.");

            if (isIncoming)
            {
                await AddToWarehouse(line.ItemId, movement.WarehouseId, line.Quantity, line.UnitCost, cancellationToken);
                // Update item current cost (WAC)
                var totalBalance = await _context.ItemWarehouseBalances
                    .Where(b => b.ItemId == line.ItemId)
                    .SumAsync(b => b.Quantity, cancellationToken);
                var totalValue = await _context.ItemWarehouseBalances
                    .Where(b => b.ItemId == line.ItemId)
                    .SumAsync(b => b.TotalValue, cancellationToken);
                item.CurrentCost = totalBalance > 0 ? totalValue / totalBalance : 0;
                if (movement.MovementType == MovementType.GoodsReceipt)
                    item.LastPurchaseCost = line.UnitCost;

                // Update Batch quantity if batch-tracked
                if (item.IsBatchTracked)
                {
                    if (!line.ItemBatchId.HasValue)
                        throw new Exception($"يجب تحديد رقم الدفعة للصنف {item.NameAr}.");

                    var batchBalance = await _context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.WarehouseId, cancellationToken);

                    if (batchBalance == null)
                    {
                        batchBalance = new ItemBatchBalance
                        {
                            ItemBatchId = line.ItemBatchId.Value,
                            WarehouseId = movement.WarehouseId,
                            Quantity = line.Quantity,
                            ReservedQuantity = 0
                        };
                        _context.ItemBatchBalances.Add(batchBalance);
                    }
                    else
                    {
                        batchBalance.Quantity += line.Quantity;
                    }
                }

                // Update Serial status and warehouse if serial-tracked
                if (item.IsSerialTracked)
                {
                    foreach (var sl in line.SerialLinks)
                    {
                        sl.ItemSerial.Status = ItemSerialStatus.Available;
                        sl.ItemSerial.WarehouseId = movement.WarehouseId;
                    }
                }
            }
            else if (isOutgoing)
            {
                await DeductFromWarehouse(line.ItemId, movement.WarehouseId, line.Quantity, cancellationToken);

                // Update Batch quantity if batch-tracked
                if (item.IsBatchTracked)
                {
                    if (!line.ItemBatchId.HasValue)
                        throw new Exception($"يجب تحديد رقم الدفعة للصنف {item.NameAr}.");

                    var batch = await _context.ItemBatches.FindAsync(new object[] { line.ItemBatchId.Value }, cancellationToken);
                    if (batch != null && batch.IsFrozen)
                        throw new Exception($"الدفعة {batch.BatchNumber} للصنف {item.NameAr} مجمدة ولا يمكن السحب منها.");

                    var batchBalance = await _context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.WarehouseId, cancellationToken);

                    if (batchBalance == null || batchBalance.Quantity < line.Quantity)
                        throw new Exception($"رصيد الدفعة غير كافٍ للصنف {item.NameAr} في المستودع المحدد.");

                    batchBalance.Quantity -= line.Quantity;
                }

                // Update Serial status if serial-tracked
                if (item.IsSerialTracked)
                {
                    foreach (var sl in line.SerialLinks)
                    {
                        sl.ItemSerial.Status = ItemSerialStatus.Issued;
                        sl.ItemSerial.WarehouseId = null;
                    }
                }
            }
        }
    }

    private async Task AddToWarehouse(int itemId, int warehouseId, decimal quantity, decimal unitCost, CancellationToken cancellationToken)
    {
        var balance = await _context.ItemWarehouseBalances
            .FirstOrDefaultAsync(b => b.ItemId == itemId && b.WarehouseId == warehouseId, cancellationToken);

        if (balance == null)
        {
            balance = new ItemWarehouseBalance
            {
                ItemId = itemId,
                WarehouseId = warehouseId,
                Quantity = quantity,
                AverageCost = unitCost,
                TotalValue = quantity * unitCost
            };
            _context.ItemWarehouseBalances.Add(balance);
        }
        else
        {
            // WAC formula: new_cost = (old_qty * old_cost + new_qty * new_cost) / (old_qty + new_qty)
            var totalValue = (balance.Quantity * balance.AverageCost) + (quantity * unitCost);
            var totalQty = balance.Quantity + quantity;
            balance.AverageCost = totalQty > 0 ? totalValue / totalQty : 0;
            balance.Quantity = totalQty;
            balance.TotalValue = totalQty * balance.AverageCost;
        }
    }

    private async Task DeductFromWarehouse(int itemId, int warehouseId, decimal quantity, CancellationToken cancellationToken)
    {
        var balance = await _context.ItemWarehouseBalances
            .FirstOrDefaultAsync(b => b.ItemId == itemId && b.WarehouseId == warehouseId, cancellationToken);

        if (balance == null || (balance.Quantity - balance.ReservedQuantity) < quantity)
            throw new Exception($"الرصيد المتاح غير كافٍ للصنف في المستودع.");

        balance.Quantity -= quantity;
        balance.TotalValue = balance.Quantity * balance.AverageCost;
    }

}
