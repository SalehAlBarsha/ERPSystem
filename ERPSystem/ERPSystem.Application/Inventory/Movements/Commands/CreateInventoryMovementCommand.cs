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
            MovementType.OpeningBalance => "OB",
            _ => "INV"
        };
        var lastMovement = await _context.InventoryMovements
            .Where(m => m.MovementNumber.StartsWith($"{prefix}-{DateTime.Now:yyyyMMdd}-"))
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

        foreach (var line in request.Lines)
        {
            var unitCost = line.UnitCost;

            if (isOutgoing || request.MovementType == MovementType.StockTransfer)
            {
                // Use current WAC for outgoing movements
                var balance = await _context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == request.WarehouseId, cancellationToken);

                if (isOutgoing)
                {
                    var available = (balance?.Quantity ?? 0) - (balance?.ReservedQuantity ?? 0);
                    if (available < line.Quantity)
                        throw new Exception($"الرصيد المتاح غير كافٍ للصنف. المتاح: {available}، المطلوب: {line.Quantity}");
                }

                unitCost = balance?.AverageCost ?? 0;
            }

            movementLines.Add(new InventoryMovementLine
            {
                ItemId = line.ItemId,
                Quantity = line.Quantity,
                UnitCost = unitCost,
                TotalCost = line.Quantity * unitCost,
                BinLocation = line.BinLocation,
                LineOrder = lineOrder++,
                Notes = line.Notes
            });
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
            CreatedAt = DateTime.UtcNow,
            Lines = movementLines
        };

        _context.InventoryMovements.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}
