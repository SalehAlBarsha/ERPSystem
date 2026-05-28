using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Application.Inventory.Movements.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Movements.Commands;

// =================== Accept Transfer ===================
public class AcceptTransferCommand : IRequest<bool>
{
    public int Id { get; set; }
    public bool PostJournalEntry { get; set; }
}

public class AcceptTransferCommandHandler : IRequestHandler<AcceptTransferCommand, bool>
{
    private readonly IERPDbContext _context;
    public AcceptTransferCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(AcceptTransferCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .Include(m => m.Lines)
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
            // Deduct from source warehouse
            var sourceBalance = await _context.ItemWarehouseBalances
                .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);

            if (sourceBalance == null || (sourceBalance.Quantity - sourceBalance.ReservedQuantity) < line.Quantity)
                throw new Exception($"الرصيد المتاح غير كافٍ في المخزن المصدر.");

            sourceBalance.Quantity -= line.Quantity;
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
        }

        movement.Status = MovementStatus.Approved;
        movement.ApprovedAt = DateTime.UtcNow;
        movement.ApprovedBy = "System";

        // Create journal entry if requested
        if (request.PostJournalEntry)
        {
            await CreateTransferJournalEntry(movement, cancellationToken);
            movement.Status = MovementStatus.Posted;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task CreateTransferJournalEntry(InventoryMovement movement, CancellationToken cancellationToken)
    {
        var settings = await _context.SystemSettings
            .Where(s => s.Group == "Inventory")
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        int GetInvAccountId(int warehouseId)
        {
            var warehouse = warehouseId == movement.WarehouseId ? movement.Warehouse : movement.DestinationWarehouse;
            if (warehouse?.InventoryAccountId != null) return warehouse.InventoryAccountId.Value;
            if (settings.TryGetValue("DefaultInventoryAccountId", out var val) && int.TryParse(val, out var id) && id > 0) return id;
            throw new Exception("يجب تحديد حساب المخزون في الإعدادات.");
        }

        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية.");
        var fiscalPeriod = await _context.FiscalPeriods
            .Where(fp => !fp.IsClosed)
            .OrderByDescending(fp => fp.StartDate)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new Exception("لا توجد فترة مالية مفتوحة في النظام.");

        var totalCost = movement.Lines.Sum(l => l.TotalCost);
        
        var lastJeForToday = await _context.JournalEntries
            .Where(je => je.EntryNumber.StartsWith($"JE-{DateTime.Now:yyyyMMdd}-"))
            .OrderByDescending(je => je.EntryNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextSeq = 1;
        if (lastJeForToday != null)
        {
            var parts = lastJeForToday.EntryNumber.Split('-');
            if (parts.Length == 3 && int.TryParse(parts[2], out var lastSeq))
            {
                nextSeq = lastSeq + 1;
            }
        }

        var journalEntry = new JournalEntry
        {
            EntryNumber = $"JE-{DateTime.Now:yyyyMMdd}-{nextSeq:D4}",
            EntryDate = movement.MovementDate,
            Description = $"تحويل مخزني {movement.MovementNumber}",
            Status = JournalEntryStatus.Posted,
            PostedAt = DateTime.UtcNow,
            PostedBy = "System",
            CreatedAt = DateTime.UtcNow,
            CurrencyId = baseCurrency.Id,
            FiscalPeriodId = fiscalPeriod.Id,
            ExchangeRate = 1,
            Lines = new List<JournalEntryLine>
            {
                new() { AccountId = GetInvAccountId(movement.DestinationWarehouseId!.Value), DebitAmount = totalCost, CreditAmount = 0, BaseDebitAmount = totalCost, BaseCreditAmount = 0, Description = $"تحويل وارد {movement.MovementNumber}", LineOrder = 1 },
                new() { AccountId = GetInvAccountId(movement.WarehouseId), DebitAmount = 0, CreditAmount = totalCost, BaseDebitAmount = 0, BaseCreditAmount = totalCost, Description = $"تحويل صادر {movement.MovementNumber}", LineOrder = 2 }
            }
        };

        _context.JournalEntries.Add(journalEntry);
        await _context.SaveChangesAsync(cancellationToken);
        movement.JournalEntryId = journalEntry.Id;
    }
}

// =================== Reject Transfer ===================
public class RejectTransferCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string RejectionReason { get; set; } = string.Empty;
}

public class RejectTransferCommandHandler : IRequestHandler<RejectTransferCommand, bool>
{
    private readonly IERPDbContext _context;
    public RejectTransferCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(RejectTransferCommand request, CancellationToken cancellationToken)
    {
        var movement = await _context.InventoryMovements
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("التحويل غير موجود.");

        if (movement.MovementType != MovementType.StockTransfer)
            throw new Exception("هذا الإجراء خاص بالتحويلات فقط.");

        if (movement.Status != MovementStatus.Pending)
            throw new Exception("يمكن رفض التحويلات المعلقة فقط.");

        movement.Status = MovementStatus.Rejected;
        movement.RejectedAt = DateTime.UtcNow;
        movement.RejectedBy = "System";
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

        if (movement.Status != MovementStatus.Approved)
            throw new Exception("يمكن ترحيل الحركات المعتمدة فقط.");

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
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status is MovementStatus.Cancelled)
            throw new Exception("الحركة ملغاة مسبقاً.");

        if (movement.Status is MovementStatus.Draft or MovementStatus.Pending)
        {
            movement.Status = MovementStatus.Cancelled;
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        // For approved/posted movements: reverse balances
        if (movement.Status is MovementStatus.Approved or MovementStatus.Posted)
        {
            foreach (var line in movement.Lines)
            {
                var isIncoming = movement.MovementType is MovementType.GoodsReceipt or MovementType.StockAddition
                    or MovementType.SalesReturn or MovementType.OverageAdjustment or MovementType.OpeningBalance;

                if (isIncoming)
                {
                    var balance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);
                    if (balance != null)
                    {
                        balance.Quantity -= line.Quantity;
                        balance.TotalValue = balance.Quantity * balance.AverageCost;
                    }
                }
                else if (movement.MovementType is MovementType.GoodsIssue or MovementType.PurchaseReturn or MovementType.ShortageAdjustment)
                {
                    var balance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);
                    if (balance != null)
                    {
                        balance.Quantity += line.Quantity;
                        balance.TotalValue = balance.Quantity * balance.AverageCost;
                    }
                }
                else if (movement.MovementType == MovementType.StockTransfer)
                {
                    // Reverse: add back to source, remove from destination
                    var sourceBalance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.WarehouseId, cancellationToken);
                    if (sourceBalance != null)
                    {
                        sourceBalance.Quantity += line.Quantity;
                        sourceBalance.TotalValue = sourceBalance.Quantity * sourceBalance.AverageCost;
                    }
                    var destBalance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == movement.DestinationWarehouseId, cancellationToken);
                    if (destBalance != null)
                    {
                        destBalance.Quantity -= line.Quantity;
                        destBalance.TotalValue = destBalance.Quantity * destBalance.AverageCost;
                    }
                }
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
    public DateTime MovementDate { get; set; }
    public string? Description { get; set; }
    public string? Reference { get; set; }
    public string? BinLocation { get; set; }
    public string? DestinationBinLocation { get; set; }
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
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status is not (MovementStatus.Draft or MovementStatus.Pending))
            throw new Exception("يمكن تعديل المسودات والمعلقات فقط.");

        movement.MovementDate = request.MovementDate;
        movement.Description = request.Description;
        movement.Reference = request.Reference;
        movement.BinLocation = request.BinLocation;
        movement.DestinationBinLocation = request.DestinationBinLocation;
        movement.UpdatedAt = DateTime.UtcNow;

        // Replace lines
        _context.InventoryMovementLines.RemoveRange(movement.Lines);
        var lineOrder = 1;
        foreach (var line in request.Lines)
        {
            movement.Lines.Add(new InventoryMovementLine
            {
                ItemId = line.ItemId,
                Quantity = line.Quantity,
                UnitCost = line.UnitCost,
                TotalCost = line.Quantity * line.UnitCost,
                BinLocation = line.BinLocation,
                LineOrder = lineOrder++,
                Notes = line.Notes
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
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
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status != MovementStatus.Draft)
            throw new Exception("يمكن حذف المسودات فقط.");

        _context.InventoryMovementLines.RemoveRange(movement.Lines);
        _context.InventoryMovements.Remove(movement);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
