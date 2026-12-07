using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ERPSystem.Domain.POS.Entities;

namespace ERPSystem.Application.Procurement.Commands;

public class QuickPurchaseLineInput
{
    public int ItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; } // Unit cost for inventory
    public decimal TaxPercentage { get; set; } = 15;
    
    // Batch details
    public string? BatchNumber { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }

    // Serial numbers
    public List<string> SerialNumbers { get; set; } = new();
}

public class CreateQuickPurchaseCommand : IRequest<int>
{
    public int VendorId { get; set; }
    public int BranchId { get; set; }
    public int WarehouseId { get; set; }
    public DateTime PurchaseDate { get; set; }
    public string? Notes { get; set; }
    public string PaymentMethod { get; set; } = "Cash"; // Cash, Credit, Bank
    public decimal PaidAmount { get; set; }
    public int? PosConfigId { get; set; }
    public int? SafeId { get; set; }
    public int? BankId { get; set; }
    public string? CurrentUserId { get; set; }
    public bool IsAdmin { get; set; } = true;
    public List<QuickPurchaseLineInput> Lines { get; set; } = new();
}

public class CreateQuickPurchaseCommandHandler : IRequestHandler<CreateQuickPurchaseCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateQuickPurchaseCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateQuickPurchaseCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines == null || !request.Lines.Any())
            throw new Exception("يجب إضافة سطر واحد على الأقل للمشتريات السريعة.");

        var useTx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory";
        await using var tx = useTx ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;

        try
        {
        var vendor = await _context.Vendors.FindAsync(new object[] { request.VendorId }, cancellationToken)
            ?? throw new Exception("المورد غير موجود.");

        // Fetch POS Config if provided
        PosConfig? posConfig = null;
        if (request.PosConfigId.HasValue && request.PosConfigId.Value > 0)
        {
            posConfig = await _context.PosConfigs
                .FirstOrDefaultAsync(c => c.Id == request.PosConfigId.Value, cancellationToken);
        }

        // 1. Generate sequential document number for quick purchase
        var todayStr = DateTime.Today.ToString("yyyyMMdd");
        var count = await _context.InventoryMovements
            .CountAsync(m => m.MovementNumber.StartsWith($"QPR-{todayStr}"), cancellationToken);
        var docNumber = $"QPR-{todayStr}-{(count + 1):D3}";

        var movementLines = new List<InventoryMovementLine>();
        int lineOrder = 1;

        decimal totalCost = 0;
        decimal totalTax = 0;

        foreach (var input in request.Lines)
        {
            var item = await _context.Items.FindAsync(new object[] { input.ItemId }, cancellationToken)
                ?? throw new Exception("الصنف غير موجود.");

            if (input.Quantity <= 0)
                throw new Exception($"الكمية يجب أن تكون أكبر من الصفر للصنف {item.NameAr}.");
            if (input.UnitPrice < 0)
                throw new Exception($"سعر الوحدة لا يمكن أن يكون سالباً للصنف {item.NameAr}.");

            var lineCost = input.Quantity * input.UnitPrice;
            var lineTax = lineCost * (input.TaxPercentage / 100);
            totalCost += lineCost;
            totalTax += lineTax;

            // Handle Batches
            int? itemBatchId = null;
            if (item.IsBatchTracked)
            {
                if (string.IsNullOrWhiteSpace(input.BatchNumber))
                    throw new Exception($"يجب تحديد رقم الدفعة للصنف {item.NameAr}.");

                var batchTrimmed = input.BatchNumber.Trim();
                var batch = await _context.ItemBatches
                    .FirstOrDefaultAsync(b => b.ItemId == input.ItemId && b.BatchNumber == batchTrimmed, cancellationToken);

                if (batch == null)
                {
                    batch = new ItemBatch
                    {
                        ItemId = input.ItemId,
                        BatchNumber = batchTrimmed,
                        ManufactureDate = input.ManufactureDate,
                        ExpiryDate = input.ExpiryDate,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.ItemBatches.Add(batch);
                    await _context.SaveChangesAsync(cancellationToken);
                }
                itemBatchId = batch.Id;
            }

            // Handle Serials
            var serialLinks = new List<InventoryMovementLineSerial>();
            if (item.IsSerialTracked)
            {
                if (input.SerialNumbers == null || input.SerialNumbers.Count != (int)input.Quantity)
                    throw new Exception($"عدد الأرقام التسلسلية يجب أن يكون مساوياً للكمية ({input.Quantity}) للصنف {item.NameAr}.");

                foreach (var sn in input.SerialNumbers)
                {
                    var snTrimmed = sn.Trim();
                    if (string.IsNullOrWhiteSpace(snTrimmed))
                        throw new Exception("الرقم التسلسلي لا يمكن أن يكون فارغاً.");

                    var serial = await _context.ItemSerials
                        .FirstOrDefaultAsync(s => s.ItemId == input.ItemId && s.SerialNumber == snTrimmed, cancellationToken);

                    if (serial != null)
                        throw new Exception($"الرقم التسلسلي {snTrimmed} للصنف {item.NameAr} موجود مسبقاً في النظام.");

                    serial = new ItemSerial
                    {
                        ItemId = input.ItemId,
                        SerialNumber = snTrimmed,
                        Status = ItemSerialStatus.Available, // Immediately available
                        WarehouseId = request.WarehouseId,
                        Cost = input.UnitPrice,
                        ItemBatchId = itemBatchId,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.ItemSerials.Add(serial);
                    serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                }
                await _context.SaveChangesAsync(cancellationToken);
            }

            // Update average cost (WAC) and warehouse balances
            if (item.TrackInventory)
            {
                var balance = await _context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == input.ItemId && b.WarehouseId == request.WarehouseId, cancellationToken);

                if (balance == null)
                {
                    balance = new ItemWarehouseBalance
                    {
                        ItemId = input.ItemId,
                        WarehouseId = request.WarehouseId,
                        Quantity = input.Quantity,
                        AverageCost = input.UnitPrice,
                        TotalValue = lineCost
                    };
                    _context.ItemWarehouseBalances.Add(balance);
                }
                else
                {
                    var oldVal = balance.Quantity * balance.AverageCost;
                    var newVal = lineCost;
                    var totalQty = balance.Quantity + input.Quantity;
                    balance.AverageCost = totalQty > 0 ? (oldVal + newVal) / totalQty : 0;
                    balance.Quantity = totalQty;
                    balance.TotalValue = totalQty * balance.AverageCost;
                }

                // Update system current cost
                item.CurrentCost = balance.AverageCost;
                item.LastPurchaseCost = input.UnitPrice;

                // Update batch balances if batch-tracked
                if (item.IsBatchTracked && itemBatchId.HasValue)
                {
                    var batchBalance = await _context.ItemBatchBalances
                        .FirstOrDefaultAsync(b => b.ItemBatchId == itemBatchId.Value && b.WarehouseId == request.WarehouseId, cancellationToken);

                    if (batchBalance == null)
                    {
                        batchBalance = new ItemBatchBalance
                        {
                            ItemBatchId = itemBatchId.Value,
                            WarehouseId = request.WarehouseId,
                            Quantity = input.Quantity,
                            ReservedQuantity = 0
                        };
                        _context.ItemBatchBalances.Add(batchBalance);
                    }
                    else
                    {
                        batchBalance.Quantity += input.Quantity;
                    }
                }
            }

            movementLines.Add(new InventoryMovementLine
            {
                ItemId = input.ItemId,
                Quantity = input.Quantity,
                UnitCost = input.UnitPrice,
                TotalCost = lineCost,
                LineOrder = lineOrder++,
                ItemBatchId = itemBatchId,
                SerialLinks = serialLinks
            });
        }

        // 2. Create the Inventory Movement record (Direct Goods Receipt)
        var movement = new InventoryMovement
        {
            MovementNumber = docNumber,
            MovementType = MovementType.GoodsReceipt,
            Status = MovementStatus.Posted, // Immediately posted
            MovementDate = request.PurchaseDate,
            Description = $"مشتريات سريعة - مستند رقم {docNumber} للفرع {request.BranchId}",
            Reference = docNumber,
            WarehouseId = request.WarehouseId,
            VendorId = request.VendorId,
            CreatedAt = DateTime.UtcNow,
            ApprovedAt = DateTime.UtcNow,
            ApprovedBy = "Quick Purchases",
            CostCenterId = posConfig?.CostCenterId,
            Lines = movementLines
        };
        _context.InventoryMovements.Add(movement);

        // 3. Map Accounting Entries (Dynamic Journal Entries)
        var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, request.PurchaseDate, cancellationToken);

        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("العملة الأساسية للنظام غير محددة.");

        var journalEntry = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = request.PurchaseDate,
            Description = $"قيد مشتريات سريعة رقم {docNumber} من المورد {vendor.NameAr}",
            Reference = docNumber,
            Status = JournalEntryStatus.Draft, // saved as draft for verification
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = baseCurrency.Id,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow
        };

        var invSettings = await _context.SystemSettings
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        int jeLineOrder = 1;

        // Debit: Inventory Account
        var warehouse = await _context.Warehouses.FindAsync(new object[] { request.WarehouseId }, cancellationToken);
        int inventoryAccountId = warehouse?.InventoryAccountId ?? 0;
        if (inventoryAccountId == 0)
        {
            if (posConfig?.InventoryAccountId != null && posConfig.InventoryAccountId.Value > 0)
            {
                inventoryAccountId = posConfig.InventoryAccountId.Value;
            }
            else
            {
                var defaultInvAccStr = invSettings.GetValueOrDefault("InventoryAccountId");
                if (int.TryParse(defaultInvAccStr, out var id)) inventoryAccountId = id;
                else throw new Exception("حساب المخزون الافتراضي غير محدد في النظام أو المستودع.");
            }
        }

        // Debit: Inventory
        journalEntry.Lines.Add(new JournalEntryLine
        {
            AccountId = inventoryAccountId,
            DebitAmount = totalCost,
            CreditAmount = 0m,
            BaseDebitAmount = totalCost,
            BaseCreditAmount = 0m,
            Description = $"إثبات مخزون المشتريات السريعة - مستند {docNumber}",
            LineOrder = jeLineOrder++,
            CostCenterId = posConfig?.CostCenterId
        });

        // Debit: Input VAT (Tax) if tax > 0
        if (totalTax > 0)
        {
            int taxId = 0;
            if (posConfig?.TaxAccountId != null && posConfig.TaxAccountId.Value > 0)
            {
                taxId = posConfig.TaxAccountId.Value;
            }
            else
            {
                var taxAccountIdStr = invSettings.GetValueOrDefault("PurchaseTaxAccountId") ?? invSettings.GetValueOrDefault("TaxAccountId");
                if (!int.TryParse(taxAccountIdStr, out taxId) || taxId <= 0)
                {
                    throw new Exception("حساب ضريبة مدخلات المشتريات غير محدد في النظام أو نقطة البيع.");
                }
            }

            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = taxId,
                DebitAmount = totalTax,
                CreditAmount = 0m,
                BaseDebitAmount = totalTax,
                BaseCreditAmount = 0m,
                Description = $"ضريبة مشتريات سريعة - مستند {docNumber}",
                LineOrder = jeLineOrder++,
                CostCenterId = posConfig?.CostCenterId
            });
        }

        var totalInvoiceAmount = totalCost + totalTax;

        // Credit: Vendor Account (if Credit purchase, or if Cash/Bank paid is less than total)
        var vendorAccountId = vendor.AccountId;
        if (vendorAccountId == null || vendorAccountId == 0)
        {
            var defaultVenAccStr = invSettings.GetValueOrDefault("VendorPayableAccountId");
            if (int.TryParse(defaultVenAccStr, out var id)) vendorAccountId = id;
            else throw new Exception("حساب ذمم الموردين الافتراضي غير محدد في النظام.");
        }

        // Recognition Entry: Credit Vendor (Liability)
        journalEntry.Lines.Add(new JournalEntryLine
        {
            AccountId = (int)vendorAccountId,
            VendorId = vendor.Id,
            DebitAmount = 0m,
            CreditAmount = totalInvoiceAmount,
            BaseDebitAmount = 0m,
            BaseCreditAmount = totalInvoiceAmount,
            Description = $"مستحقات المشتريات السريعة للمورد {vendor.NameAr} - مستند {docNumber}",
            LineOrder = jeLineOrder++,
            CostCenterId = posConfig?.CostCenterId
        });

        // Payment Entry: If payment method is cash/bank or we paid cash
        if (request.PaymentMethod != "Credit" || request.PaidAmount > 0)
        {
            var amtPaid = request.PaymentMethod == "Credit" ? request.PaidAmount : totalInvoiceAmount;
            
            // Debit Vendor (reduce liability)
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = (int)vendorAccountId,
                VendorId = vendor.Id,
                DebitAmount = amtPaid,
                CreditAmount = 0m,
                BaseDebitAmount = amtPaid,
                BaseCreditAmount = 0m,
                Description = $"سداد للمورد - مشتريات سريعة - مستند {docNumber}",
                LineOrder = jeLineOrder++,
                CostCenterId = posConfig?.CostCenterId
            });

            // Credit Cash/Safe or Bank Account
            int payAccountId = 0;
            if (request.PaymentMethod == "Bank")
            {
                Bank? bank;
                if (request.BankId.HasValue)
                {
                    bank = await _context.Banks.FirstOrDefaultAsync(b => b.Id == request.BankId.Value && b.IsActive, cancellationToken)
                        ?? throw new Exception("البنك المحدد غير موجود أو غير نشط.");
                    if (!request.IsAdmin && !string.IsNullOrEmpty(request.CurrentUserId))
                    {
                        var hasBankAccess = await _context.UserBanks.AnyAsync(ub => ub.UserId == request.CurrentUserId && ub.BankId == bank.Id, cancellationToken);
                        if (!hasBankAccess)
                            throw new UnauthorizedAccessException("ليس لديك صلاحية الصرف من هذا البنك.");
                    }
                }
                else
                {
                    IQueryable<Bank> bankQuery = _context.Banks.Where(b => b.IsActive);
                    if (!request.IsAdmin && !string.IsNullOrEmpty(request.CurrentUserId))
                        bankQuery = bankQuery.Where(b => _context.UserBanks.Any(ub => ub.UserId == request.CurrentUserId && ub.BankId == b.Id));
                    bank = await bankQuery.FirstOrDefaultAsync(cancellationToken);
                }

                if (bank != null) payAccountId = bank.AccountId;
                else throw new Exception("لا توجد بنوك نشطة متاحة لسداد المشتريات.");
            }
            else // Cash
            {
                Safe? safe;
                if (request.SafeId.HasValue)
                {
                    safe = await _context.Safes.FirstOrDefaultAsync(s => s.Id == request.SafeId.Value && s.IsActive, cancellationToken)
                        ?? throw new Exception("الخزينة المحددة غير موجودة أو غير نشطة.");
                    if (!request.IsAdmin && !string.IsNullOrEmpty(request.CurrentUserId))
                    {
                        var hasSafeAccess = await _context.UserSafes.AnyAsync(us => us.UserId == request.CurrentUserId && us.SafeId == safe.Id, cancellationToken);
                        if (!hasSafeAccess)
                            throw new UnauthorizedAccessException("ليس لديك صلاحية الصرف من هذه الخزينة.");
                    }
                }
                else
                {
                    IQueryable<Safe> safeQuery = _context.Safes.Where(s => s.IsActive);
                    if (!request.IsAdmin && !string.IsNullOrEmpty(request.CurrentUserId))
                        safeQuery = safeQuery.Where(s => _context.UserSafes.Any(us => us.UserId == request.CurrentUserId && us.SafeId == s.Id));
                    safe = await safeQuery.FirstOrDefaultAsync(cancellationToken);
                }

                if (safe != null) payAccountId = safe.AccountId;
                else throw new Exception("لا توجد خزائن نشطة متاحة لسداد المشتريات.");
            }

            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = payAccountId,
                DebitAmount = 0m,
                CreditAmount = amtPaid,
                BaseDebitAmount = 0m,
                BaseCreditAmount = amtPaid,
                Description = $"سداد للمورد من المشتريات السريعة - مستند {docNumber}",
                LineOrder = jeLineOrder++,
                CostCenterId = posConfig?.CostCenterId
            });
        }

        _context.JournalEntries.Add(journalEntry);
        movement.JournalEntry = journalEntry;

        await _context.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);
        return movement.Id;
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
