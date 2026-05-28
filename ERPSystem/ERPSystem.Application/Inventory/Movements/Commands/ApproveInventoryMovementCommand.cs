using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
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
            .Include(m => m.Warehouse)
            .Include(m => m.DestinationWarehouse)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new Exception("الحركة غير موجودة.");

        if (movement.Status != MovementStatus.Draft)
            throw new Exception("يمكن اعتماد المسودات فقط.");

        // Update balances
        await UpdateBalances(movement, cancellationToken);

        movement.Status = MovementStatus.Approved;
        movement.ApprovedAt = DateTime.UtcNow;
        movement.ApprovedBy = "System"; // Will be replaced by current user from auth context

        // Optionally create journal entry
        if (request.PostJournalEntry)
        {
            await CreateJournalEntry(movement, cancellationToken);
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

            if (movement.MovementType == MovementType.StockTransfer)
            {
                // Transfer: decrease source, increase destination
                await DeductFromWarehouse(line.ItemId, movement.WarehouseId, line.Quantity, cancellationToken);
                await AddToWarehouse(line.ItemId, movement.DestinationWarehouseId!.Value, line.Quantity, line.UnitCost, cancellationToken);
            }
            else if (isIncoming)
            {
                await AddToWarehouse(line.ItemId, movement.WarehouseId, line.Quantity, line.UnitCost, cancellationToken);
                // Update item current cost (WAC)
                var item = await _context.Items.FindAsync(new object[] { line.ItemId }, cancellationToken);
                if (item != null)
                {
                    var totalBalance = await _context.ItemWarehouseBalances
                        .Where(b => b.ItemId == line.ItemId)
                        .SumAsync(b => b.Quantity, cancellationToken);
                    var totalValue = await _context.ItemWarehouseBalances
                        .Where(b => b.ItemId == line.ItemId)
                        .SumAsync(b => b.TotalValue, cancellationToken);
                    item.CurrentCost = totalBalance > 0 ? totalValue / totalBalance : 0;
                    if (movement.MovementType == MovementType.GoodsReceipt)
                        item.LastPurchaseCost = line.UnitCost;
                }
            }
            else if (isOutgoing)
            {
                await DeductFromWarehouse(line.ItemId, movement.WarehouseId, line.Quantity, cancellationToken);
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

    private async Task CreateJournalEntry(InventoryMovement movement, CancellationToken cancellationToken)
    {
        // Load settings for account IDs
        var settings = await _context.SystemSettings
            .Where(s => s.Group == "Inventory")
            .ToListAsync(cancellationToken);
        var settingsDict = settings.ToDictionary(s => s.Key, s => s.Value);

        int GetAccountId(string key)
        {
            if (settingsDict.TryGetValue(key, out var val) && int.TryParse(val, out var id) && id > 0)
                return id;
            throw new Exception($"يجب تحديد {key} في إعدادات المخزون قبل ترحيل القيد.");
        }

        // Get warehouse-specific or default inventory account
        int GetInventoryAccountId(int warehouseId)
        {
            var warehouse = warehouseId == movement.WarehouseId ? movement.Warehouse :
                            movement.DestinationWarehouse;
            return warehouse?.InventoryAccountId ?? GetAccountId("DefaultInventoryAccountId");
        }

        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية معرفة في النظام.");

        var fiscalPeriod = await _context.FiscalPeriods.FirstOrDefaultAsync(cancellationToken)
            ?? throw new Exception("لا توجد فترة مالية معرفة في النظام.");

        var totalCost = movement.Lines.Sum(l => l.TotalCost);
        var jeCount = await _context.JournalEntries.CountAsync(cancellationToken);
        
        var journalEntry = new JournalEntry
        {
            EntryNumber = $"JE-{DateTime.Now:yyyyMMdd}-{(jeCount + 1):D4}",
            EntryDate = movement.MovementDate,
            Description = $"{movement.MovementNumber} - {movement.Description}",
            Status = JournalEntryStatus.Posted,
            PostedAt = DateTime.UtcNow,
            PostedBy = "System",
            CreatedAt = DateTime.UtcNow,
            CurrencyId = baseCurrency.Id,
            FiscalPeriodId = fiscalPeriod.Id,
            ExchangeRate = 1,
            Lines = new List<JournalEntryLine>()
        };

        int lineOrder = 1;

        switch (movement.MovementType)
        {
            case MovementType.GoodsReceipt:
                // Dr: Inventory, Cr: Vendor/Payable
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetAccountId("DefaultCOGSAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
            case MovementType.StockAddition:
                // Dr: Inventory, Cr: Gain
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetAccountId("InventoryGainAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
            case MovementType.GoodsIssue:
                // Dr: COGS/Expense, Cr: Inventory
                journalEntry.Lines.Add(CreateJELine(GetAccountId("DefaultCOGSAccountId"), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
            case MovementType.StockTransfer:
                // Dr: Destination Inventory, Cr: Source Inventory
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.DestinationWarehouseId!.Value), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
            case MovementType.ShortageAdjustment:
                // Dr: Loss, Cr: Inventory
                journalEntry.Lines.Add(CreateJELine(GetAccountId("InventoryLossAccountId"), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
            case MovementType.OverageAdjustment:
                // Dr: Inventory, Cr: Gain
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetAccountId("InventoryGainAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
            case MovementType.OpeningBalance:
                // Dr: Inventory, Cr: Opening Balance equity
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetAccountId("OpeningBalanceAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
            case MovementType.PurchaseReturn:
                // Dr: Vendor/Payable, Cr: Inventory
                journalEntry.Lines.Add(CreateJELine(GetAccountId("DefaultCOGSAccountId"), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
            case MovementType.SalesReturn:
                // Dr: Inventory, Cr: COGS
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++));
                journalEntry.Lines.Add(CreateJELine(GetAccountId("DefaultCOGSAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++));
                break;
        }

        _context.JournalEntries.Add(journalEntry);
        await _context.SaveChangesAsync(cancellationToken);
        movement.JournalEntryId = journalEntry.Id;
    }

    private static JournalEntryLine CreateJELine(int accountId, decimal debit, decimal credit, string description, int lineOrder)
    {
        return new JournalEntryLine
        {
            AccountId = accountId,
            DebitAmount = debit,
            CreditAmount = credit,
            BaseDebitAmount = debit,
            BaseCreditAmount = credit,
            Description = description,
            LineOrder = lineOrder
        };
    }
}
