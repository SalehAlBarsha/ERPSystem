using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Movements.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Movements.Commands;

public class CreateInventoryMovementCommand : IRequest<int>
{
    public MovementType MovementType { get; set; }
    public DateTime MovementDate { get; set; }
    public string? Description { get; set; }
    public string? Reference { get; set; }
    public int WarehouseId { get; set; }
    public int? DestinationWarehouseId { get; set; }
    public string? BinLocation { get; set; }
    public string? DestinationBinLocation { get; set; }
    public IssueReason? IssueReason { get; set; }
    public AdditionReason? AdditionReason { get; set; }
    public int? VendorId { get; set; }
    public int? CustomerId { get; set; }
    public int? PurchaseOrderId { get; set; }
    public int? SalesOrderId { get; set; }
    public int? CostCenterId { get; set; }
    public List<InventoryMovementLineInput> Lines { get; set; } = new();
}

public class CreateInventoryMovementCommandHandler : IRequestHandler<CreateInventoryMovementCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateInventoryMovementCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateInventoryMovementCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines == null || !request.Lines.Any())
            throw new Exception("يجب إضافة سطر واحد على الأقل.");

        // Validate cost center requirement for Goods Issue
        var settings = await _context.SystemSettings
            .Where(s => s.Group == "Inventory")
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        var requireCostCenter = settings.TryGetValue("InventoryRequireCostCenter", out var reqVal) ? reqVal == "true" : true;
        var allowNegative = settings.TryGetValue("AllowNegativeInventory", out var anVal) && anVal == "true";

        if (request.MovementType == MovementType.GoodsIssue && requireCostCenter && !request.CostCenterId.HasValue)
            throw new Exception("يجب تحديد مركز التكلفة لإذن الصرف.");

        // Validate transfer has destination
        if (request.MovementType == MovementType.StockTransfer)
        {
            if (!request.DestinationWarehouseId.HasValue)
                throw new Exception("يجب تحديد المستودع الوجهة للتحويل.");
            if (request.DestinationWarehouseId == request.WarehouseId)
                throw new Exception("لا يمكن التحويل من وإلى نفس المستودع.");
        }

        // Validate return movements
        if (request.MovementType == MovementType.PurchaseReturn && !request.VendorId.HasValue)
            throw new Exception("يجب تحديد المورد لمرتد المشتريات.");
        if (request.MovementType == MovementType.SalesReturn && !request.CustomerId.HasValue)
            throw new Exception("يجب تحديد العميل لمرتد المبيعات.");

        // Generate movement number
        var prefix = request.MovementType switch
        {
            MovementType.GoodsReceipt => "GR",
            MovementType.StockAddition => "SA",
            MovementType.GoodsIssue => "GI",
            MovementType.StockTransfer => "ST",
            MovementType.PurchaseReturn => "PR",
            MovementType.SalesReturn => "SR",
            MovementType.ShortageAdjustment => "ADJ-S",
            MovementType.OverageAdjustment => "ADJ-O",
            MovementType.StockAdjustment => "ADJ",
            MovementType.OpeningBalance => "OB",
            _ => "INV"
        };
        var todayStr = DateTime.Now.ToString("yyyyMMdd");
        var lastMovement = await _context.InventoryMovements
            .Where(m => m.MovementNumber.StartsWith($"{prefix}-{todayStr}-"))
            .OrderByDescending(m => m.MovementNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextSeq = 1;
        if (lastMovement != null)
        {
            var parts = lastMovement.MovementNumber.Split('-');
            var seqStr = parts[^1];
            if (int.TryParse(seqStr, out var lastSeq))
            {
                nextSeq = lastSeq + 1;
            }
        }
        var movementNumber = $"{prefix}-{DateTime.Now:yyyyMMdd}-{nextSeq:D4}";

        // For outgoing movements (issue, shortage, purchase return): auto-fill UnitCost with current WAC
        var isOutgoing = request.MovementType is MovementType.GoodsIssue or MovementType.ShortageAdjustment or MovementType.PurchaseReturn;
        
        var lineOrder = 1;
        var movementLines = new List<InventoryMovementLine>();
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

            var lineIsOutgoing = (request.MovementType is MovementType.GoodsIssue or MovementType.ShortageAdjustment or MovementType.PurchaseReturn)
                || (request.MovementType == MovementType.StockAdjustment && line.IsShortage);

            var lineIsIncoming = (request.MovementType is MovementType.GoodsReceipt or MovementType.StockAddition
                or MovementType.SalesReturn or MovementType.OverageAdjustment or MovementType.OpeningBalance)
                || (request.MovementType == MovementType.StockAdjustment && !line.IsShortage);

            if (lineIsOutgoing || request.MovementType == MovementType.StockTransfer)
            {
                // Use current WAC for outgoing movements and transfers
                var balance = await _context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == request.WarehouseId, cancellationToken);

                var available = (balance?.Quantity ?? 0) - (balance?.ReservedQuantity ?? 0);
                if (!allowNegative && available < effectiveQuantity)
                {
                    var action = request.MovementType == MovementType.StockTransfer ? "للتحويل" : 
                        (request.MovementType is MovementType.ShortageAdjustment or MovementType.StockAdjustment ? "لتسوية العجز" : "للصرف");
                    throw new Exception($"الرصيد المتاح غير كافٍ للصنف {item.NameAr} {action}. المتاح: {available}، المطلوب: {effectiveQuantity}");
                }

                if (request.MovementType == MovementType.ShortageAdjustment || (request.MovementType == MovementType.StockAdjustment && line.IsShortage))
                {
                    unitCost = unitCost > 0 ? unitCost : ((balance?.AverageCost > 0) ? balance.AverageCost : item.CurrentCost);
                }
                else
                {
                    unitCost = (balance?.AverageCost > 0) ? balance.AverageCost : item.CurrentCost;
                }

                // For StockTransfer: reserve quantity in source warehouse
                if (request.MovementType == MovementType.StockTransfer)
                {
                    if (balance == null)
                    {
                        balance = new ItemWarehouseBalance
                        {
                            ItemId = line.ItemId,
                            WarehouseId = request.WarehouseId,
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
                        .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == request.WarehouseId, cancellationToken);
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
                    var isIncoming = lineIsIncoming;

                    if (isIncoming)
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
                    if ((lineIsOutgoing || request.MovementType == MovementType.StockTransfer) && batch.IsFrozen)
                    {
                        throw new Exception($"الدفعة {batch.BatchNumber} للصنف {item.NameAr} مجمدة ولا يمكن السحب منها أو تحويلها.");
                    }
                }
                itemBatchId = batch.Id;

                // For StockTransfer: reserve batch quantity in source warehouse
                if (request.MovementType == MovementType.StockTransfer)
                {
                    var sourceBatch = await _context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == batch.Id && b.WarehouseId == request.WarehouseId, cancellationToken);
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
                IsShortage = request.MovementType == MovementType.StockAdjustment
                    ? line.IsShortage
                    : (request.MovementType != MovementType.OverageAdjustment)
            };

            if (item.IsSerialTracked)
            {
                if (effectiveQuantity % 1 != 0)
                    throw new Exception($"الكمية يجب أن تكون عدداً صحيحاً للأصناف المتتبعة بالرقم التسلسلي ({item.NameAr}).");

                int requiredSerialCount = (int)effectiveQuantity;
                if (line.SerialNumbers == null || line.SerialNumbers.Count != requiredSerialCount)
                    throw new Exception($"عدد الأرقام التسلسلية يجب أن يكون مساوياً للكمية ({requiredSerialCount}) للصنف {item.NameAr}.");

                var isIncoming = lineIsIncoming;

                foreach (var sn in line.SerialNumbers)
                {
                    var snTrimmed = sn.Trim();
                    if (string.IsNullOrWhiteSpace(snTrimmed))
                        throw new Exception("الرقم التسلسلي لا يمكن أن يكون فارغاً.");

                    if (!seenSerialsInMovement.Add((line.ItemId, snTrimmed.ToLower())))
                        throw new Exception($"الرقم التسلسلي {snTrimmed} مكرر داخل نفس الحركة للصنف {item.NameAr}.");

                    var serial = await _context.ItemSerials
                        .FirstOrDefaultAsync(s => s.ItemId == line.ItemId && s.SerialNumber == snTrimmed, cancellationToken);

                    if (isIncoming)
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
                        await _context.SaveChangesAsync(cancellationToken);
                    }
                    else
                    {
                        // Outgoing/Transfer
                        if (serial == null)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} غير موجود في النظام للصنف {item.NameAr}.");

                        if (serial.Status != ItemSerialStatus.Available)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} للصنف {item.NameAr} غير متاح (الحالة الحالية: {serial.Status}).");

                        if (serial.WarehouseId != request.WarehouseId)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} للصنف {item.NameAr} غير موجود في المستودع المحدد للصرف.");

                        var inPendingMovement = await _context.InventoryMovementLineSerials
                            .AnyAsync(ls => ls.ItemSerialId == serial.Id &&
                                (ls.InventoryMovementLine.InventoryMovement.Status == MovementStatus.Draft ||
                                 ls.InventoryMovementLine.InventoryMovement.Status == MovementStatus.Pending), cancellationToken);
                        if (inPendingMovement)
                            throw new Exception($"الرقم التسلسلي {snTrimmed} مرتبط بحركة مسودة أو معلقة أخرى.");

                        if (request.MovementType == MovementType.StockTransfer)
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

            movementLines.Add(movLine);
        }

        // Determine initial status
        var status = request.MovementType == MovementType.StockTransfer
            ? MovementStatus.Pending
            : MovementStatus.Draft;

        var entity = new InventoryMovement
        {
            MovementNumber = movementNumber,
            MovementType = request.MovementType,
            Status = status,
            MovementDate = request.MovementDate,
            Description = request.Description,
            Reference = request.Reference,
            WarehouseId = request.WarehouseId,
            DestinationWarehouseId = request.DestinationWarehouseId,
            BinLocation = request.BinLocation,
            DestinationBinLocation = request.DestinationBinLocation,
            IssueReason = request.IssueReason,
            AdditionReason = request.AdditionReason,
            VendorId = request.VendorId,
            CustomerId = request.CustomerId,
            PurchaseOrderId = request.PurchaseOrderId,
            SalesOrderId = request.SalesOrderId,
            CostCenterId = request.CostCenterId,
            CreatedAt = DateTime.UtcNow,
            Lines = movementLines
        };

        _context.InventoryMovements.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}
