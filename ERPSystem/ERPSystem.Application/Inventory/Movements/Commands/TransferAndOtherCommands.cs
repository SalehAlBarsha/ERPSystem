using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Application.Inventory.Movements.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Movements.Commands;

// =================== Accept Transfer ===================
public class AcceptTransferCommand : IRequest<bool>
{
    public int Id { get; set; }
    public bool PostJournalEntry { get; set; }
    public string? ApprovedBy { get; set; }
}

public class AcceptTransferCommandHandler : IRequestHandler<AcceptTransferCommand, bool>
{
    private readonly IERPDbContext _context;
    public AcceptTransferCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(AcceptTransferCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
                .ThenInclude(l => l.SerialLinks)
                    .ThenInclude(sl => sl.ItemSerial)
            .Include(m => m.Warehouse)
            .Include(m => m.DestinationWarehouse)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("التحويل غير موجود.");

        if (movement.MovementType != MovementType.StockTransfer)
            throw new Exception("هذا الإجراء خاص بالتحويلات فقط.");

        if (movement.Status != MovementStatus.Pending)
            throw new Exception("يمكن قبول التحويلات المعلقة فقط.");

        // Update balances: deduct from source, add to destination
        foreach (var line in movement.Lines)
        {
            var item = await _context.Items.FindAsync(new object[] { line.ItemId }, cancellationToken)
                ?? throw new Exception("الصنف غير موجود.");

            // Deduct from source warehouse
            var sourceBalance = await _context.ItemWarehouseBalances
                .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);

            if (sourceBalance == null || sourceBalance.Quantity < line.Quantity)
                throw new Exception($"الرصيد غير كافٍ للصنف {item.NameAr} في المخزن المصدر.");

            sourceBalance.Quantity -= line.Quantity;
            sourceBalance.ReservedQuantity = Math.Max(0, sourceBalance.ReservedQuantity - line.Quantity);
            sourceBalance.TotalValue = sourceBalance.Quantity * sourceBalance.AverageCost;

            // Add to destination warehouse (with same cost - no WAC change)
            var destBalance = await _context.ItemWarehouseBalances
                .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.DestinationWarehouseId, cancellationToken);

            if (destBalance == null)
            {
                destBalance = new ItemWarehouseBalance
                {
                    ItemId = line.ItemId,
                    WarehouseId = movement.DestinationWarehouseId!.Value,
                    Quantity = line.Quantity,
                    AverageCost = line.UnitCost,
                    TotalValue = line.Quantity * line.UnitCost
                };
                _context.ItemWarehouseBalances.Add(destBalance);
            }
            else
            {
                var totalValue = (destBalance.Quantity * destBalance.AverageCost) + (line.Quantity * line.UnitCost);
                var totalQty = destBalance.Quantity + line.Quantity;
                destBalance.AverageCost = totalQty > 0 ? totalValue / totalQty : 0;
                destBalance.Quantity = totalQty;
                destBalance.TotalValue = totalQty * destBalance.AverageCost;
            }

            // Update Batch balance
            if (item.IsBatchTracked)
            {
                if (!line.ItemBatchId.HasValue)
                    throw new Exception($"يجب تحديد رقم الدفعة للصنف {item.NameAr}.");

                var sourceBatch = await _context.ItemBatchBalances
                    .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.WarehouseId, cancellationToken);
                if (sourceBatch == null || sourceBatch.Quantity < line.Quantity)
                    throw new Exception($"رصيد الدفعة غير كافٍ للصنف {item.NameAr} في مخزن المصدر.");

                var batch = await _context.ItemBatches.FindAsync(new object[] { line.ItemBatchId.Value }, cancellationToken);
                if (batch != null && batch.IsFrozen)
                    throw new Exception($"الدفعة {batch.BatchNumber} للصنف {item.NameAr} مجمدة ولا يمكن تحويلها.");

                sourceBatch.Quantity -= line.Quantity;
                sourceBatch.ReservedQuantity = Math.Max(0, sourceBatch.ReservedQuantity - line.Quantity);

                var destBatch = await _context.ItemBatchBalances
                    .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.DestinationWarehouseId, cancellationToken);
                if (destBatch == null)
                {
                    destBatch = new ItemBatchBalance
                    {
                        ItemBatchId = line.ItemBatchId.Value,
                        WarehouseId = movement.DestinationWarehouseId!.Value,
                        Quantity = line.Quantity,
                        ReservedQuantity = 0
                    };
                    _context.ItemBatchBalances.Add(destBatch);
                }
                else
                {
                    destBatch.Quantity += line.Quantity;
                }
            }

            // Update Serial warehouse
            if (item.IsSerialTracked)
            {
                foreach (var sl in line.SerialLinks)
                {
                    sl.ItemSerial.WarehouseId = movement.DestinationWarehouseId;
                    sl.ItemSerial.Status = ItemSerialStatus.Available;
                }
            }
        }

        movement.Status = MovementStatus.Approved;
        movement.ApprovedAt = DateTime.UtcNow;
        movement.ApprovedBy = string.IsNullOrWhiteSpace(request.ApprovedBy) ? "System" : request.ApprovedBy;

        // Create journal entry if requested
        if (request.PostJournalEntry)
        {
            await InventoryJournalEntryHelper.CreateJournalEntry(_context, movement, cancellationToken, movement.ApprovedBy);
            movement.Status = MovementStatus.Posted;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// =================== Reject Transfer ===================
public class RejectTransferCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string RejectionReason { get; set; } = string.Empty;
    public string? RejectedBy { get; set; }
}

public class RejectTransferCommandHandler : IRequestHandler<RejectTransferCommand, bool>
{
    private readonly IERPDbContext _context;
    public RejectTransferCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(RejectTransferCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
                .ThenInclude(l => l.SerialLinks)
                    .ThenInclude(sl => sl.ItemSerial)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("التحويل غير موجود.");

        if (movement.MovementType != MovementType.StockTransfer)
            throw new Exception("هذا الإجراء خاص بالتحويلات فقط.");

        if (movement.Status != MovementStatus.Pending)
            throw new Exception("يمكن رفض التحويلات المعلقة فقط.");

        // Release reserved quantities in source warehouse
        await InventoryMovementReversalHelper.ReleasePendingTransferReservationsAsync(_context, movement, cancellationToken);

        movement.Status = MovementStatus.Rejected;
        movement.RejectedAt = DateTime.UtcNow;
        movement.RejectedBy = string.IsNullOrWhiteSpace(request.RejectedBy) ? "System" : request.RejectedBy;
        movement.RejectionReason = request.RejectionReason;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// =================== Post Movement Journal Entry ===================
public class PostMovementJournalEntryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class PostMovementJournalEntryCommandHandler : IRequestHandler<PostMovementJournalEntryCommand, bool>
{
    private readonly IERPDbContext _context;
    public PostMovementJournalEntryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(PostMovementJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
            .Include(m => m.Warehouse)
            .Include(m => m.DestinationWarehouse)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status != MovementStatus.Approved && movement.Status != MovementStatus.Posted)
            throw new Exception("يمكن ترحيل الحركات المعتمدة أو المرحلة فقط.");

        if (movement.JournalEntryId.HasValue)
            throw new Exception("تم ترحيل القيد مسبقاً.");

        // Create the journal entry using shared logic helper
        await InventoryJournalEntryHelper.CreateJournalEntry(_context, movement, cancellationToken);
        movement.Status = MovementStatus.Posted;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// =================== Cancel Movement ===================
public class CancelInventoryMovementCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class CancelInventoryMovementCommandHandler : IRequestHandler<CancelInventoryMovementCommand, bool>
{
    private readonly IERPDbContext _context;
    public CancelInventoryMovementCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(CancelInventoryMovementCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
                .ThenInclude(l => l.SerialLinks)
                    .ThenInclude(s => s.ItemSerial)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status is MovementStatus.Cancelled)
            throw new Exception("الحركة ملغاة مسبقاً.");

        if (movement.Status is MovementStatus.Draft or MovementStatus.Pending)
        {
            if (movement.MovementType == MovementType.StockTransfer && movement.Status == MovementStatus.Pending)
            {
                await InventoryMovementReversalHelper.ReleasePendingTransferReservationsAsync(_context, movement, cancellationToken);
            }
            else if (movement.Status == MovementStatus.Draft)
            {
                await InventoryMovementReversalHelper.CleanupDraftIncomingSerialsAsync(_context, movement, cancellationToken);
            }

            movement.Status = MovementStatus.Cancelled;
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        // For approved/posted movements: reverse balances
        if (movement.Status is MovementStatus.Approved or MovementStatus.Posted)
        {
            await InventoryMovementReversalHelper.ReverseApprovedOrPostedMovementAsync(
                _context, movement, reReserveTransfer: false, cancellationToken);

            // Reverse Journal Entry if exists
            if (movement.JournalEntryId.HasValue)
            {
                await InventoryJournalEntryHelper.ReverseJournalEntry(_context, movement.JournalEntryId.Value, cancellationToken);
            }
        }

        movement.Status = MovementStatus.Cancelled;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// =================== Update Movement (Draft/Pending only) ===================
public class UpdateInventoryMovementCommand : IRequest<bool>
{
    public int Id { get; set; }
    public MovementType? MovementType { get; set; }
    public DateTime MovementDate { get; set; }
    public string? Description { get; set; }
    public string? Reference { get; set; }
    public string? BinLocation { get; set; }
    public string? DestinationBinLocation { get; set; }
    public IssueReason? IssueReason { get; set; }
    public AdditionReason? AdditionReason { get; set; }
    public int? CostCenterId { get; set; }
    public List<InventoryMovementLineInput> Lines { get; set; } = new();
}

public class UpdateInventoryMovementCommandHandler : IRequestHandler<UpdateInventoryMovementCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateInventoryMovementCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateInventoryMovementCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
                .ThenInclude(l => l.SerialLinks)
                    .ThenInclude(sl => sl.ItemSerial)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status is not (MovementStatus.Draft or MovementStatus.Pending))
            throw new Exception("يمكن تعديل المسودات والمعلقات فقط.");

        var useTx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory" && _context.Database.CurrentTransaction == null;
        await using var tx = useTx ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;

        // Validate cost center requirement and negative inventory setting
        var settings = await _context.SystemSettings
            .Where(s => s.Group == "Inventory")
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        var requireCostCenter = settings.TryGetValue("InventoryRequireCostCenter", out var reqVal) ? reqVal == "true" : true;
        var allowNegative = settings.TryGetValue("AllowNegativeInventory", out var anVal) && anVal == "true";

        if (movement.MovementType == MovementType.GoodsIssue && requireCostCenter && !request.CostCenterId.HasValue)
            throw new Exception("يجب تحديد مركز التكلفة لإذن الصرف.");

        if (request.MovementType.HasValue && movement.MovementType is MovementType.ShortageAdjustment or MovementType.OverageAdjustment or MovementType.StockAdjustment)
        {
            movement.MovementType = request.MovementType.Value;
        }
        if (request.IssueReason.HasValue)
            movement.IssueReason = request.IssueReason;
        if (request.AdditionReason.HasValue)
            movement.AdditionReason = request.AdditionReason;

        movement.MovementDate = request.MovementDate;
        movement.Description = request.Description;
        movement.Reference = request.Reference;
        movement.BinLocation = request.BinLocation;
        movement.DestinationBinLocation = request.DestinationBinLocation;
        movement.CostCenterId = request.CostCenterId;
        movement.UpdatedAt = DateTime.UtcNow;

        // Release pending transfer reservations if updating a Pending StockTransfer
        if (movement.MovementType == MovementType.StockTransfer && movement.Status == MovementStatus.Pending)
        {
            await InventoryMovementReversalHelper.ReleasePendingTransferReservationsAsync(_context, movement, cancellationToken);
        }

        // Remove old serial links and orphaned serials created by this draft movement
        await InventoryMovementReversalHelper.CleanupDraftIncomingSerialsAsync(_context, movement, cancellationToken);

        // Replace lines
        _context.InventoryMovementLines.RemoveRange(movement.Lines);
        await _context.SaveChangesAsync(cancellationToken);

        var lineOrder = 1;
        var isOutgoing = movement.MovementType is MovementType.GoodsIssue or MovementType.ShortageAdjustment or MovementType.PurchaseReturn;
        var seenSerialsInMovement = new HashSet<(int ItemId, string Serial)>();

        foreach (var line in request.Lines)
        {
            var item = await _context.Items.FindAsync(new object[] { line.ItemId }, cancellationToken)
                ?? throw new Exception("الصنف غير موجود.");

            if (!item.TrackInventory)
                throw new Exception($"الصنف {item.NameAr} غير مفعّل لتتبع المخزون (خدمي) ولا يمكن إدراجه في حركة مخزنية.");

            if (line.Quantity <= 0)
                throw new Exception($"الكمية يجب أن تكون أكبر من الصفر للصنف {item.NameAr}.");
            if (line.UnitCost < 0)
                throw new Exception($"تكلفة الوحدة لا يمكن أن تكون سالبة للصنف {item.NameAr}.");

            var effectiveQuantity = line.Quantity;
            var unitCost = line.UnitCost;

            // Handle UOM conversion to primary unit of measure
            if (line.UnitOfMeasureId.HasValue && item.SecondaryUOMId.HasValue && line.UnitOfMeasureId == item.SecondaryUOMId && item.ConversionFactor > 0)
            {
                effectiveQuantity = line.Quantity * item.ConversionFactor;
                unitCost = item.ConversionFactor > 0 ? unitCost / item.ConversionFactor : unitCost;
            }

            var lineIsOutgoing = isOutgoing || (movement.MovementType == MovementType.StockAdjustment && line.IsShortage);
            var lineIsIncoming = (movement.MovementType is MovementType.GoodsReceipt or MovementType.StockAddition
                or MovementType.SalesReturn or MovementType.OverageAdjustment or MovementType.OpeningBalance)
                || (movement.MovementType == MovementType.StockAdjustment && !line.IsShortage);

            if (lineIsOutgoing || movement.MovementType == MovementType.StockTransfer)
            {
                var balance = await _context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);

                var available = (balance?.Quantity ?? 0) - (balance?.ReservedQuantity ?? 0);
                if (!allowNegative && available < effectiveQuantity)
                {
                    var action = movement.MovementType == MovementType.StockTransfer ? "للتحويل" :
                        (movement.MovementType is MovementType.ShortageAdjustment or MovementType.StockAdjustment ? "لتسوية العجز" : "للصرف");
                    throw new Exception($"الرصيد المتاح غير كافٍ للصنف {item.NameAr} {action}. المتاح: {available}، المطلوب: {effectiveQuantity}");
                }

                if (movement.MovementType == MovementType.ShortageAdjustment || (movement.MovementType == MovementType.StockAdjustment && line.IsShortage))
                {
                    unitCost = unitCost > 0 ? unitCost : ((balance?.AverageCost > 0) ? balance.AverageCost : item.CurrentCost);
                }
                else
                {
                    unitCost = (balance?.AverageCost > 0) ? balance.AverageCost : item.CurrentCost;
                }

                if (movement.MovementType == MovementType.StockTransfer)
                {
                    if (balance == null)
                    {
                        balance = new ItemWarehouseBalance
                        {
                            ItemId = line.ItemId,
                            WarehouseId = movement.WarehouseId,
                            Quantity = 0,
                            ReservedQuantity = effectiveQuantity,
                            AverageCost = item.CurrentCost
                        };
                        _context.ItemWarehouseBalances.Add(balance);
                    }
                    else
                    {
                        balance.ReservedQuantity += effectiveQuantity;
                    }
                }
            }
            else
            {
                if (lineIsIncoming && unitCost <= 0)
                {
                    var balance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);
                    unitCost = (balance?.AverageCost > 0) ? balance.AverageCost : item.CurrentCost;
                }
            }

            int? itemBatchId = null;
            if (item.IsBatchTracked)
            {
                if (string.IsNullOrWhiteSpace(line.BatchNumber))
                    throw new Exception($"يجب تحديد رقم الدفعة للصنف {item.NameAr}.");

                var batchNumberTrimmed = line.BatchNumber.Trim();
                var batch = await _context.ItemBatches
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.BatchNumber == batchNumberTrimmed, cancellationToken);

                if (batch == null)
                {
                    if (lineIsIncoming)
                    {
                        batch = new ItemBatch
                        {
                            ItemId = line.ItemId,
                            BatchNumber = batchNumberTrimmed,
                            ManufactureDate = line.ManufactureDate,
                            ExpiryDate = line.ExpiryDate,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.ItemBatches.Add(batch);
                        await _context.SaveChangesAsync(cancellationToken);
                    }
                    else
                    {
                        throw new Exception($"الدفعة رقم {batchNumberTrimmed} غير موجودة للصنف {item.NameAr}.");
                    }
                }
                else
                {
                    if ((lineIsOutgoing || movement.MovementType == MovementType.StockTransfer) && batch.IsFrozen)
                    {
                        throw new Exception($"الدفعة {batch.BatchNumber} للصنف {item.NameAr} مجمدة ولا يمكن السحب منها أو تحويلها.");
                    }
                }
                itemBatchId = batch.Id;

                if (movement.MovementType == MovementType.StockTransfer)
                {
                    var sourceBatch = await _context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == batch.Id && b.WarehouseId == movement.WarehouseId, cancellationToken);
                    var batchAvailable = (sourceBatch?.Quantity ?? 0) - (sourceBatch?.ReservedQuantity ?? 0);
                    if (!allowNegative && batchAvailable < effectiveQuantity)
                        throw new Exception($"رصيد الدفعة {batch.BatchNumber} غير كافٍ للتحويل للصنف {item.NameAr}. المتاح: {batchAvailable}، المطلوب: {effectiveQuantity}");
                    if (sourceBatch != null)
                    {
                        sourceBatch.ReservedQuantity += effectiveQuantity;
                    }
                }
            }

            var movLine = new InventoryMovementLine
            {
                ItemId = line.ItemId,
                Quantity = effectiveQuantity,
                UnitCost = unitCost,
                TotalCost = effectiveQuantity * unitCost,
                BinLocation = line.BinLocation,
                LineOrder = lineOrder++,
                Notes = line.Notes,
                ItemBatchId = itemBatchId,
                IsShortage = movement.MovementType == MovementType.StockAdjustment
                    ? line.IsShortage
                    : (movement.MovementType != MovementType.OverageAdjustment)
            };

            if (item.IsSerialTracked)
            {
                if (effectiveQuantity % 1 != 0)
                    throw new Exception($"الكمية يجب أن تكون عدداً صحيحاً للأصناف المتتبعة بالرقم التسلسلي ({item.NameAr}).");

                int requiredSerialCount = (int)effectiveQuantity;
                if (line.SerialNumbers == null || line.SerialNumbers.Count != requiredSerialCount)
                    throw new Exception($"عدد الأرقام التسلسلية يجب أن يكون مساوياً للكمية ({requiredSerialCount}) للصنف {item.NameAr}.");

                foreach (var sn in line.SerialNumbers)
                {
                    var snTrimmed = sn.Trim();
                    if (string.IsNullOrWhiteSpace(snTrimmed))
                        throw new Exception("الرقم التسلسلي لا يمكن أن يكون فارغاً.");

                    if (!seenSerialsInMovement.Add((line.ItemId, snTrimmed.ToLower())))
                        throw new Exception($"الرقم التسلسلي {snTrimmed} مكرر داخل نفس الحركة للصنف {item.NameAr}.");

                    var serial = await _context.ItemSerials
                        .FirstOrDefaultAsync(s => s.ItemId == line.ItemId && s.SerialNumber == snTrimmed, cancellationToken);

                    if (lineIsIncoming)
                    {
                        if (serial != null)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} للصنف {item.NameAr} موجود مسبقاً في النظام.");

                        serial = new ItemSerial
                        {
                            ItemId = line.ItemId,
                            SerialNumber = snTrimmed,
                            Status = ItemSerialStatus.Reserved,
                            WarehouseId = null,
                            Cost = unitCost,
                            ItemBatchId = itemBatchId,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.ItemSerials.Add(serial);
                    }
                    else
                    {
                        if (serial == null)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} غير موجود في النظام للصنف {item.NameAr}.");

                        if (serial.Status != ItemSerialStatus.Available)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} للصنف {item.NameAr} غير متاح (الحالة الحالية: {serial.Status}).");

                        if (serial.WarehouseId != movement.WarehouseId)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} للصنف {item.NameAr} غير موجود في المستودع المحدد للصرف.");

                        var inPendingMovement = await _context.InventoryMovementLineSerials
                            .AnyAsync(ls => ls.ItemSerialId == serial.Id &&
                                ls.InventoryMovementLine.InventoryMovementId != movement.Id &&
                                (ls.InventoryMovementLine.InventoryMovement.Status == MovementStatus.Draft ||
                                 ls.InventoryMovementLine.InventoryMovement.Status == MovementStatus.Pending), cancellationToken);
                        if (inPendingMovement)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} مرتبط بحركة مسودة أو معلقة أخرى.");

                        if (movement.MovementType == MovementType.StockTransfer)
                        {
                            serial.Status = ItemSerialStatus.Reserved;
                        }
                    }

                    movLine.SerialLinks.Add(new InventoryMovementLineSerial
                    {
                        ItemSerial = serial
                    });
                }
            }

            movement.Lines.Add(movLine);
        }

        await _context.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);
        return true;
    }
}

// =================== Delete Movement (Draft only) ===================
public class DeleteInventoryMovementCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteInventoryMovementCommandHandler : IRequestHandler<DeleteInventoryMovementCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteInventoryMovementCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteInventoryMovementCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
                .ThenInclude(l => l.SerialLinks)
                    .ThenInclude(sl => sl.ItemSerial)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status != MovementStatus.Draft)
            throw new Exception("يمكن حذف المسودات فقط.");

        await InventoryMovementReversalHelper.CleanupDraftIncomingSerialsAsync(_context, movement, cancellationToken);

        _context.InventoryMovementLines.RemoveRange(movement.Lines);
        _context.InventoryMovements.Remove(movement);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// =================== Recall Movement (Posted/Approved only) ===================
public class RecallInventoryMovementCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class RecallInventoryMovementCommandHandler : IRequestHandler<RecallInventoryMovementCommand, bool>
{
    private readonly IERPDbContext _context;
    public RecallInventoryMovementCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(RecallInventoryMovementCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
                .ThenInclude(l => l.SerialLinks)
                    .ThenInclude(s => s.ItemSerial)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status is not (MovementStatus.Approved or MovementStatus.Posted))
            throw new Exception("يمكن استرجاع الحركات المعتمدة أو المرحّلة فقط.");

        bool isTransfer = movement.MovementType == MovementType.StockTransfer;
        await InventoryMovementReversalHelper.ReverseApprovedOrPostedMovementAsync(
            _context, movement, reReserveTransfer: isTransfer, cancellationToken);

        // Delete associated Journal Entry if exists
        if (movement.JournalEntryId.HasValue)
        {
            var je = await _context.JournalEntries
                .Include(j => j.Lines)
                .FirstOrDefaultAsync(j => j.Id == movement.JournalEntryId.Value, cancellationToken);
            if (je != null)
            {
                if (je.Status == JournalEntryStatus.Posted)
                {
                    await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, je, isReversal: true, "Inventory-Recall", cancellationToken);
                }
                _context.JournalEntryLines.RemoveRange(je.Lines);
                _context.JournalEntries.Remove(je);
            }
            movement.JournalEntryId = null;
        }

        // Transfers return to Pending (with reserved stock); other movements return to Draft
        movement.Status = isTransfer ? MovementStatus.Pending : MovementStatus.Draft;
        movement.ApprovedAt = null;
        movement.ApprovedBy = null;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class InventoryMovementReversalHelper
{
    public static async Task ReleasePendingTransferReservationsAsync(IERPDbContext context, InventoryMovement movement, CancellationToken cancellationToken)
    {
        foreach (var line in movement.Lines)
        {
            var sourceBalance = await context.ItemWarehouseBalances
                .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);
            if (sourceBalance != null)
            {
                sourceBalance.ReservedQuantity = Math.Max(0, sourceBalance.ReservedQuantity - line.Quantity);
            }

            if (line.ItemBatchId.HasValue)
            {
                var sourceBatch = await context.ItemBatchBalances
                    .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.WarehouseId, cancellationToken);
                if (sourceBatch != null)
                {
                    sourceBatch.ReservedQuantity = Math.Max(0, sourceBatch.ReservedQuantity - line.Quantity);
                }
            }

            foreach (var sl in line.SerialLinks)
            {
                if (sl.ItemSerial != null && sl.ItemSerial.Status == ItemSerialStatus.Reserved)
                {
                    sl.ItemSerial.Status = ItemSerialStatus.Available;
                }
            }
        }
    }

    public static async Task CleanupDraftIncomingSerialsAsync(IERPDbContext context, InventoryMovement movement, CancellationToken cancellationToken)
    {
        foreach (var oldLine in movement.Lines)
        {
            var links = await context.InventoryMovementLineSerials
                .Include(sl => sl.ItemSerial)
                .Where(sl => sl.InventoryMovementLineId == oldLine.Id)
                .ToListAsync(cancellationToken);

            foreach (var link in links)
            {
                var os = link.ItemSerial;
                context.InventoryMovementLineSerials.Remove(link);
                if (os != null && os.Status == ItemSerialStatus.Reserved && os.WarehouseId == null)
                {
                    context.ItemSerials.Remove(os);
                }
            }
        }
    }

    public static async Task ReverseApprovedOrPostedMovementAsync(
        IERPDbContext context,
        InventoryMovement movement,
        bool reReserveTransfer,
        CancellationToken cancellationToken)
    {
        var settings = await context.SystemSettings
            .Where(s => s.Group == "Inventory")
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        var allowNegative = settings.TryGetValue("AllowNegativeInventory", out var anVal) && anVal == "true";

        foreach (var line in movement.Lines)
        {
            var isIncoming = movement.MovementType is MovementType.GoodsReceipt or MovementType.StockAddition
                or MovementType.SalesReturn or MovementType.OverageAdjustment or MovementType.OpeningBalance
                || (movement.MovementType == MovementType.StockAdjustment && !line.IsShortage);

            var isOutgoing = movement.MovementType is MovementType.GoodsIssue
                or MovementType.PurchaseReturn or MovementType.ShortageAdjustment
                || (movement.MovementType == MovementType.StockAdjustment && line.IsShortage);

            var item = await context.Items.FindAsync(new object[] { line.ItemId }, cancellationToken)
                ?? throw new Exception("الصنف غير موجود.");

            if (isIncoming)
            {
                var balance = await context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);
                if (balance != null)
                {
                    var oldQty = balance.Quantity - line.Quantity;
                    if (!allowNegative && oldQty < balance.ReservedQuantity)
                        throw new Exception($"لا يمكن إلغاء أو استرجاع الحركة لأن الرصيد المتاح للصنف {item.NameAr} تم استخدامه أو حجزه بالفعل.");

                    var oldValue = balance.TotalValue - (line.Quantity * line.UnitCost);
                    balance.AverageCost = oldQty > 0 ? Math.Max(0, oldValue / oldQty) : 0;
                    balance.Quantity = oldQty;
                    balance.TotalValue = oldQty * balance.AverageCost;
                }

                // Recalculate Item.CurrentCost across all warehouse balances
                var allBalances = await context.ItemWarehouseBalances
                    .Where(b => b.ItemId == line.ItemId)
                    .ToListAsync(cancellationToken);
                var totalBalance = allBalances.Sum(b => b.Quantity);
                var totalValue = allBalances.Sum(b => b.TotalValue);
                item.CurrentCost = totalBalance > 0 ? Math.Max(0, totalValue / totalBalance) : 0;

                // Reverse Batch Balance
                if (item.IsBatchTracked && line.ItemBatchId.HasValue)
                {
                    var batchBalance = await context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.WarehouseId, cancellationToken);
                    if (batchBalance != null)
                    {
                        if (!allowNegative && batchBalance.Quantity < line.Quantity)
                            throw new Exception($"رصيد الدفعة للصنف {item.NameAr} تم استخدامه بالفعل ولا يمكن عكس الحركة.");
                        batchBalance.Quantity -= line.Quantity;
                    }
                }

                // Reverse Serials: verify still available in this warehouse before deleting
                if (item.IsSerialTracked)
                {
                    foreach (var sl in line.SerialLinks.ToList())
                    {
                        if (sl.ItemSerial != null)
                        {
                            if (sl.ItemSerial.Status != ItemSerialStatus.Available || sl.ItemSerial.WarehouseId != movement.WarehouseId)
                                throw new Exception($"لا يمكن عكس الحركة لأن الرقم التسلسلي {sl.ItemSerial.SerialNumber} تم صرفه أو نقله بالفعل.");
                            context.InventoryMovementLineSerials.Remove(sl);
                            context.ItemSerials.Remove(sl.ItemSerial);
                        }
                    }
                }
            }
            else if (isOutgoing)
            {
                var balance = await context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);
                if (balance != null)
                {
                    balance.Quantity += line.Quantity;
                    balance.TotalValue = balance.Quantity * balance.AverageCost;
                }

                // Reverse Batch Balance
                if (item.IsBatchTracked && line.ItemBatchId.HasValue)
                {
                    var batchBalance = await context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.WarehouseId, cancellationToken);
                    if (batchBalance != null)
                        batchBalance.Quantity += line.Quantity;
                }

                // Reverse Serials: make Available and place back in source warehouse
                if (item.IsSerialTracked)
                {
                    foreach (var sl in line.SerialLinks)
                    {
                        if (sl.ItemSerial != null)
                        {
                            sl.ItemSerial.Status = ItemSerialStatus.Available;
                            sl.ItemSerial.WarehouseId = movement.WarehouseId;
                        }
                    }
                }
            }
            else if (movement.MovementType == MovementType.StockTransfer)
            {
                var destBalance = await context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.DestinationWarehouseId, cancellationToken);
                if (destBalance != null)
                {
                    if (!allowNegative && (destBalance.Quantity - destBalance.ReservedQuantity) < line.Quantity)
                        throw new Exception($"الرصيد المتاح للصنف {item.NameAr} في المستودع الوجهة غير كافٍ لعكس التحويل.");
                    destBalance.Quantity -= line.Quantity;
                    destBalance.TotalValue = destBalance.Quantity * destBalance.AverageCost;
                }

                var sourceBalance = await context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);
                if (sourceBalance != null)
                {
                    sourceBalance.Quantity += line.Quantity;
                    if (reReserveTransfer)
                        sourceBalance.ReservedQuantity += line.Quantity;
                    sourceBalance.TotalValue = sourceBalance.Quantity * sourceBalance.AverageCost;
                }

                // Reverse Batch Balance
                if (item.IsBatchTracked && line.ItemBatchId.HasValue)
                {
                    var destBatch = await context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.DestinationWarehouseId, cancellationToken);
                    if (destBatch != null)
                    {
                        if (!allowNegative && destBatch.Quantity < line.Quantity)
                            throw new Exception($"رصيد الدفعة للصنف {item.NameAr} في المستودع الوجهة غير كافٍ لعكس التحويل.");
                        destBatch.Quantity -= line.Quantity;
                    }

                    var sourceBatch = await context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == line.ItemBatchId.Value && b.WarehouseId == movement.WarehouseId, cancellationToken);
                    if (sourceBatch != null)
                    {
                        sourceBatch.Quantity += line.Quantity;
                        if (reReserveTransfer)
                            sourceBatch.ReservedQuantity += line.Quantity;
                    }
                }

                // Reverse Serials: move back to source warehouse
                if (item.IsSerialTracked)
                {
                    foreach (var sl in line.SerialLinks)
                    {
                        if (sl.ItemSerial != null)
                        {
                            sl.ItemSerial.WarehouseId = movement.WarehouseId;
                            sl.ItemSerial.Status = reReserveTransfer ? ItemSerialStatus.Reserved : ItemSerialStatus.Available;
                        }
                    }
                }
            }
        }

        // Reverse Purchase Order received quantities if linked
        if (movement.MovementType == MovementType.GoodsReceipt && movement.PurchaseOrderId.HasValue)
        {
            var po = await context.PurchaseOrders
                .Include(p => p.Lines)
                .FirstOrDefaultAsync(p => p.Id == movement.PurchaseOrderId.Value, cancellationToken);
            if (po != null)
            {
                foreach (var line in movement.Lines)
                {
                    var poLine = po.Lines.FirstOrDefault(l => l.ItemId == line.ItemId);
                    if (poLine != null)
                    {
                        poLine.ReceivedQuantity -= line.Quantity;
                        if (poLine.ReceivedQuantity < 0) poLine.ReceivedQuantity = 0;
                    }
                }

                if (po.Lines.All(l => l.ReceivedQuantity >= l.Quantity))
                    po.Status = PurchaseOrderStatus.FullyReceived;
                else if (po.Lines.Any(l => l.ReceivedQuantity > 0))
                    po.Status = PurchaseOrderStatus.PartiallyReceived;
                else
                    po.Status = PurchaseOrderStatus.Approved;
            }

            if (!string.IsNullOrWhiteSpace(movement.Reference))
            {
                var gr = await context.GoodsReceipts
                    .FirstOrDefaultAsync(g => g.ReceiptNumber == movement.Reference, cancellationToken);
                if (gr != null)
                {
                    gr.Status = GoodsReceiptStatus.Canceled;
                }
            }
        }
    }
}
