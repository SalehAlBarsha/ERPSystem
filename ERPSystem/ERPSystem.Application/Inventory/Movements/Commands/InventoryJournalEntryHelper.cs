using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Movements.Commands;

public static class InventoryJournalEntryHelper
{
    public static async Task CreateJournalEntry(IERPDbContext context, InventoryMovement movement, CancellationToken cancellationToken, string? postedBy = null)
    {
        // Load settings for account IDs
        var settings = await context.SystemSettings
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
            return warehouse?.InventoryAccountId ?? GetAccountId("InventoryAccountId");
        }

        var baseCurrency = await context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية معرفة في النظام.");

        var fiscalPeriod = await context.FiscalPeriods
            .Where(fp => !fp.IsClosed && fp.StartDate <= movement.MovementDate && fp.EndDate >= movement.MovementDate)
            .OrderByDescending(fp => fp.StartDate)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await context.FiscalPeriods
                .Where(fp => !fp.IsClosed)
                .OrderByDescending(fp => fp.StartDate)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new Exception("لا توجد فترة مالية مفتوحة في النظام.");

        var totalCost = movement.Lines.Sum(l => l.TotalCost);
        var entries = await context.JournalEntries
            .AsNoTracking()
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .Select(j => j.EntryNumber)
            .ToListAsync(cancellationToken);

        int maxNum = 0;
        foreach (var entryNum in entries)
        {
            var parts = entryNum.Split('-');
            if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed))
            {
                if (parsed > maxNum) maxNum = parsed;
            }
        }
        int nextNum = maxNum + 1;

        var journalEntry = new JournalEntry
        {
            EntryNumber = $"JE-{nextNum:D6}",
            EntryDate = movement.MovementDate,
            Description = $"{movement.MovementNumber} - {movement.Description}",
            Status = JournalEntryStatus.Posted,
            PostedAt = DateTime.UtcNow,
            PostedBy = string.IsNullOrWhiteSpace(postedBy) ? (string.IsNullOrWhiteSpace(movement.ApprovedBy) ? "System" : movement.ApprovedBy) : postedBy,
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
                // Dr: Inventory, Cr: Vendor Payable (or temporary clearing account)
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                if (movement.VendorId.HasValue)
                {
                    var vendor = await context.Vendors.FindAsync(new object[] { movement.VendorId.Value }, cancellationToken);
                    if (vendor?.AccountId > 0)
                        journalEntry.Lines.Add(CreateJELine(vendor.AccountId.Value, 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                    else
                        journalEntry.Lines.Add(CreateJELine(GetAccountId("GoodsInTransitAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                }
                else
                    journalEntry.Lines.Add(CreateJELine(GetAccountId("GoodsInTransitAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.StockAddition:
                // Dr: Inventory, Cr: Gain
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                journalEntry.Lines.Add(CreateJELine(GetAccountId("InventoryAdjustmentAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.GoodsIssue:
                // Dr: COGS/Expense, Cr: Inventory
                journalEntry.Lines.Add(CreateJELine(GetAccountId("COGSAccountId"), totalCost, 0, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.StockTransfer:
                if (!movement.DestinationWarehouseId.HasValue)
                    throw new Exception("المستودع الوجهة مطلوب للتحويل المخزني.");
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.DestinationWarehouseId.Value), totalCost, 0, $"تحويل وارد {movement.MovementNumber}", lineOrder++, movement.CostCenterId));
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), 0, totalCost, $"تحويل صادر {movement.MovementNumber}", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.ShortageAdjustment:
                // Dr: Loss, Cr: Inventory
                journalEntry.Lines.Add(CreateJELine(GetAccountId("InventoryAdjustmentAccountId"), totalCost, 0, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.OverageAdjustment:
                // Dr: Inventory, Cr: Gain
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                journalEntry.Lines.Add(CreateJELine(GetAccountId("InventoryAdjustmentAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.OpeningBalance:
                // Dr: Inventory, Cr: Opening Balance equity
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                journalEntry.Lines.Add(CreateJELine(GetAccountId("OpeningBalanceEquityAccountId"), 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.PurchaseReturn:
                // Dr: Vendor/Payable (or PurchaseReturnAccountId), Cr: Inventory
                int? purchaseReturnDrAccountId = null;
                if (movement.VendorId.HasValue)
                {
                    var prVendor = await context.Vendors.FindAsync(new object[] { movement.VendorId.Value }, cancellationToken);
                    if (prVendor?.AccountId > 0)
                        purchaseReturnDrAccountId = prVendor.AccountId.Value;
                }
                journalEntry.Lines.Add(CreateJELine(purchaseReturnDrAccountId ?? GetAccountId("PurchaseReturnAccountId"), totalCost, 0, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.SalesReturn:
                // Dr: Inventory, Cr: COGS (reversing cost of goods sold for returned items)
                int cogsAccountId;
                try
                {
                    cogsAccountId = GetAccountId("COGSAccountId");
                }
                catch
                {
                    cogsAccountId = GetAccountId("SalesReturnAccountId");
                }
                journalEntry.Lines.Add(CreateJELine(GetInventoryAccountId(movement.WarehouseId), totalCost, 0, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                journalEntry.Lines.Add(CreateJELine(cogsAccountId, 0, totalCost, movement.Description ?? "", lineOrder++, movement.CostCenterId));
                break;
            case MovementType.StockAdjustment:
                // Compound entry for single adjustment voucher containing both shortage and overage lines
                var overageLines = movement.Lines.Where(l => !l.IsShortage).ToList();
                var shortageLines = movement.Lines.Where(l => l.IsShortage).ToList();
                var overageCost = overageLines.Sum(l => l.TotalCost);
                var shortageCost = shortageLines.Sum(l => l.TotalCost);

                int invAccId = GetInventoryAccountId(movement.WarehouseId);
                int adjAccId = GetAccountId("InventoryAdjustmentAccountId");

                // 1. Overage side (فائض): Dr Inventory, Cr Gain
                if (overageCost > 0)
                {
                    journalEntry.Lines.Add(CreateJELine(
                        invAccId,
                        overageCost,
                        0,
                        $"فائض تسوية مخزنية - {movement.MovementNumber}",
                        lineOrder++,
                        movement.CostCenterId));

                    journalEntry.Lines.Add(CreateJELine(
                        adjAccId,
                        0,
                        overageCost,
                        $"أرباح وفائض تسوية مخزنية - {movement.MovementNumber}",
                        lineOrder++,
                        movement.CostCenterId));
                }

                // 2. Shortage side (عجز): Dr Loss, Cr Inventory
                if (shortageCost > 0)
                {
                    journalEntry.Lines.Add(CreateJELine(
                        adjAccId,
                        shortageCost,
                        0,
                        $"خسائر وعجز تسوية مخزنية - {movement.MovementNumber}",
                        lineOrder++,
                        movement.CostCenterId));

                    journalEntry.Lines.Add(CreateJELine(
                        invAccId,
                        0,
                        shortageCost,
                        $"عجز تسوية مخزنية - {movement.MovementNumber}",
                        lineOrder++,
                        movement.CostCenterId));
                }
                break;
        }

        context.JournalEntries.Add(journalEntry);
        await context.SaveChangesAsync(cancellationToken);
        movement.JournalEntryId = journalEntry.Id;
    }

    public static async Task<JournalEntry> CreateCompoundAdjustmentJournalEntry(
        IERPDbContext context,
        InventoryMovement stockAdjustmentMovement,
        CancellationToken cancellationToken)
    {
        await CreateJournalEntry(context, stockAdjustmentMovement, cancellationToken);
        return (await context.JournalEntries.FindAsync(new object[] { stockAdjustmentMovement.JournalEntryId!.Value }, cancellationToken))!;
    }

    public static async Task<JournalEntry> CreateCompoundAdjustmentJournalEntry(
        IERPDbContext context,
        InventoryMovement? shortageMovement,
        InventoryMovement? overageMovement,
        CancellationToken cancellationToken)
    {
        if (shortageMovement == null && overageMovement == null)
            throw new Exception("لا توجد حركات تسوية لإنشاء قيد مركب.");

        // If only one exists, delegate to single CreateJournalEntry
        if (shortageMovement == null && overageMovement != null)
        {
            await CreateJournalEntry(context, overageMovement, cancellationToken);
            return await context.JournalEntries.FindAsync(new object[] { overageMovement.JournalEntryId!.Value }, cancellationToken)!;
        }

        if (shortageMovement != null && overageMovement == null)
        {
            await CreateJournalEntry(context, shortageMovement, cancellationToken);
            return await context.JournalEntries.FindAsync(new object[] { shortageMovement.JournalEntryId!.Value }, cancellationToken)!;
        }

        // Both shortage and overage exist: Build a single COMPOUND journal entry!
        var settings = await context.SystemSettings
            .Where(s => s.Group == "Inventory")
            .ToListAsync(cancellationToken);
        var settingsDict = settings.ToDictionary(s => s.Key, s => s.Value);

        int GetAccountId(string key)
        {
            if (settingsDict.TryGetValue(key, out var val) && int.TryParse(val, out var id) && id > 0)
                return id;
            throw new Exception($"يجب تحديد {key} في إعدادات المخزون قبل ترحيل القيد.");
        }

        int warehouseId = shortageMovement!.WarehouseId > 0 ? shortageMovement.WarehouseId : overageMovement!.WarehouseId;
        var warehouse = await context.Warehouses.FindAsync(new object[] { warehouseId }, cancellationToken);
        int inventoryAccountId = warehouse?.InventoryAccountId ?? GetAccountId("InventoryAccountId");
        int adjustmentAccountId = GetAccountId("InventoryAdjustmentAccountId");

        var baseCurrency = await context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية معرفة في النظام.");

        var fiscalPeriod = await context.FiscalPeriods
            .Where(fp => !fp.IsClosed)
            .OrderByDescending(fp => fp.StartDate)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new Exception("لا توجد فترة مالية مفتوحة في النظام.");

        var shortageCost = shortageMovement.Lines.Sum(l => l.TotalCost);
        var overageCost = overageMovement!.Lines.Sum(l => l.TotalCost);

        var entries = await context.JournalEntries
            .AsNoTracking()
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .Select(j => j.EntryNumber)
            .ToListAsync(cancellationToken);

        int maxNum = 0;
        foreach (var entryNum in entries)
        {
            var parts = entryNum.Split('-');
            if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed))
            {
                if (parsed > maxNum) maxNum = parsed;
            }
        }
        int nextNum = maxNum + 1;

        var refCode = !string.IsNullOrWhiteSpace(shortageMovement.Reference) ? shortageMovement.Reference : overageMovement.Reference;
        var entryDate = shortageMovement.MovementDate;

        var journalEntry = new JournalEntry
        {
            EntryNumber = $"JE-{nextNum:D6}",
            EntryDate = entryDate,
            Description = $"تسوية جردية مركبة (عجز وفائض) - مرجع: {refCode} ({shortageMovement.MovementNumber} / {overageMovement.MovementNumber})",
            Reference = refCode,
            Status = JournalEntryStatus.Posted,
            PostedAt = DateTime.UtcNow,
            PostedBy = string.IsNullOrWhiteSpace(shortageMovement.ApprovedBy) ? "System" : shortageMovement.ApprovedBy,
            CreatedAt = DateTime.UtcNow,
            CurrencyId = baseCurrency.Id,
            FiscalPeriodId = fiscalPeriod.Id,
            ExchangeRate = 1,
            Lines = new List<JournalEntryLine>()
        };

        int lineOrder = 1;

        // 1. جانب الفائض (الزيادة):
        // Dr: حـ/ المخزون (Inventory)
        // Cr: حـ/ تسوية المخزون (Gain/Adjustment)
        if (overageCost > 0)
        {
            journalEntry.Lines.Add(CreateJELine(
                inventoryAccountId,
                overageCost,
                0,
                $"فائض تسوية مخزنية - {overageMovement.MovementNumber} - {overageMovement.Description}",
                lineOrder++,
                overageMovement.CostCenterId));

            journalEntry.Lines.Add(CreateJELine(
                adjustmentAccountId,
                0,
                overageCost,
                $"أرباح وفائض تسوية مخزنية - {overageMovement.MovementNumber}",
                lineOrder++,
                overageMovement.CostCenterId));
        }

        // 2. جانب العجز (النقص):
        // Dr: حـ/ تسوية المخزون (Loss/Adjustment)
        // Cr: حـ/ المخزون (Inventory)
        if (shortageCost > 0)
        {
            journalEntry.Lines.Add(CreateJELine(
                adjustmentAccountId,
                shortageCost,
                0,
                $"خسائر وعجز تسوية مخزنية - {shortageMovement.MovementNumber}",
                lineOrder++,
                shortageMovement.CostCenterId));

            journalEntry.Lines.Add(CreateJELine(
                inventoryAccountId,
                0,
                shortageCost,
                $"عجز تسوية مخزنية - {shortageMovement.MovementNumber} - {shortageMovement.Description}",
                lineOrder++,
                shortageMovement.CostCenterId));
        }

        context.JournalEntries.Add(journalEntry);
        await context.SaveChangesAsync(cancellationToken);

        shortageMovement.JournalEntryId = journalEntry.Id;
        overageMovement.JournalEntryId = journalEntry.Id;
        await context.SaveChangesAsync(cancellationToken);

        return journalEntry;
    }

    public static async Task ReverseJournalEntry(IERPDbContext context, int journalEntryId, CancellationToken cancellationToken)
    {
        var original = await context.JournalEntries
            .Include(je => je.Lines)
            .FirstOrDefaultAsync(je => je.Id == journalEntryId, cancellationToken);
        
        if (original == null) return;
        
        var baseCurrency = await context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية معرفة في النظام.");

        var reverseDate = DateTime.Today;
        var fiscalPeriod = await context.FiscalPeriods
            .Where(fp => !fp.IsClosed && fp.StartDate <= reverseDate && fp.EndDate >= reverseDate)
            .OrderByDescending(fp => fp.StartDate)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await context.FiscalPeriods
                .Where(fp => !fp.IsClosed)
                .OrderByDescending(fp => fp.StartDate)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new Exception("لا توجد فترة مالية مفتوحة في النظام.");

        var entries = await context.JournalEntries
            .AsNoTracking()
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .Select(j => j.EntryNumber)
            .ToListAsync(cancellationToken);

        int maxNum = 0;
        foreach (var entryNum in entries)
        {
            var parts = entryNum.Split('-');
            if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed))
            {
                if (parsed > maxNum) maxNum = parsed;
            }
        }
        int nextNum = maxNum + 1;

        var reverseJe = new JournalEntry
        {
            EntryNumber = $"JE-{nextNum:D6}",
            EntryDate = DateTime.Today,
            Description = $"قيد عكسي للقيد رقم {original.EntryNumber} بسبب إلغاء الحركة",
            Status = JournalEntryStatus.Posted,
            PostedAt = DateTime.UtcNow,
            PostedBy = "System",
            CreatedAt = DateTime.UtcNow,
            CurrencyId = baseCurrency.Id,
            FiscalPeriodId = fiscalPeriod.Id,
            ExchangeRate = 1,
            Lines = original.Lines.Select(l => new JournalEntryLine
            {
                AccountId = l.AccountId,
                DebitAmount = l.CreditAmount,
                CreditAmount = l.DebitAmount,
                BaseDebitAmount = l.BaseCreditAmount,
                BaseCreditAmount = l.BaseDebitAmount,
                Description = $"عكس: {l.Description}",
                LineOrder = l.LineOrder,
                CostCenterId = l.CostCenterId
            }).ToList()
        };

        context.JournalEntries.Add(reverseJe);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static JournalEntryLine CreateJELine(int accountId, decimal debit, decimal credit, string description, int lineOrder, int? costCenterId = null)
    {
        return new JournalEntryLine
        {
            AccountId = accountId,
            DebitAmount = debit,
            CreditAmount = credit,
            BaseDebitAmount = debit,
            BaseCreditAmount = credit,
            Description = description,
            LineOrder = lineOrder,
            CostCenterId = costCenterId
        };
    }
}
