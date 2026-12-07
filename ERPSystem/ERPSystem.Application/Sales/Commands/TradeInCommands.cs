using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Accounting.Vouchers.Commands;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Commands;

public class CreateTradeInCommand : IRequest<int>
{
    public int CustomerId { get; set; }
    public int ItemId { get; set; }
    public string DeviceDescription { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string DeviceCondition { get; set; } = string.Empty;
    public decimal PurchasePrice { get; set; }
    public string SettlementType { get; set; } = "InvoiceOffset"; // InvoiceOffset or CashOut
    public int DestinationWarehouseId { get; set; }
    public int BranchId { get; set; }
    public int? SafeId { get; set; }
    public string? Notes { get; set; }
    public string? CurrentUserId { get; set; }
    public bool IsAdmin { get; set; } = true;
}

public class CreateTradeInCommandHandler : IRequestHandler<CreateTradeInCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateTradeInCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateTradeInCommand request, CancellationToken cancellationToken)
    {
        var customer = await _context.Customers.FindAsync(new object[] { request.CustomerId }, cancellationToken)
            ?? throw new Exception("العميل غير موجود.");

        var item = await _context.Items.FindAsync(new object[] { request.ItemId }, cancellationToken)
            ?? throw new Exception("الصنف غير موجود.");

        var warehouse = await _context.Warehouses.FindAsync(new object[] { request.DestinationWarehouseId }, cancellationToken)
            ?? throw new Exception("المستودع المحدد غير موجود.");

        var branch = await _context.Branches.FindAsync(new object[] { request.BranchId }, cancellationToken)
            ?? throw new Exception("الفرع غير موجود.");

        if (request.PurchasePrice <= 0)
            throw new Exception("يجب أن يكون سعر الشراء أكبر من الصفر.");

        // Generate Transaction Number
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        var prefix = settings?.TradeInPrefix ?? "TI-";
        var todayStr = DateTime.Today.ToString("yyyyMMdd");
        var count = await _context.TradeInTransactions.CountAsync(t => t.TransactionNumber.StartsWith($"{prefix}{todayStr}"), cancellationToken);
        var transactionNumber = $"{prefix}{todayStr}-{(count + 1):D3}";

        // 1. Register ItemSerial if serial tracked
        ItemSerial? serialObj = null;
        if (item.IsSerialTracked)
        {
            if (string.IsNullOrEmpty(request.SerialNumber))
                throw new Exception("يجب إدخال الرقم التسلسلي للجهاز المستعمل.");

            // Check if serial already exists
            var existingSerial = await _context.ItemSerials
                .FirstOrDefaultAsync(s => s.ItemId == request.ItemId && s.SerialNumber == request.SerialNumber, cancellationToken);

            if (existingSerial != null)
            {
                existingSerial.Status = ItemSerialStatus.TradeIn;
                existingSerial.WarehouseId = request.DestinationWarehouseId;
                serialObj = existingSerial;
            }
            else
            {
                serialObj = new ItemSerial
                {
                    ItemId = request.ItemId,
                    SerialNumber = request.SerialNumber,
                    Status = ItemSerialStatus.TradeIn,
                    WarehouseId = request.DestinationWarehouseId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.ItemSerials.Add(serialObj);
            }
        }

        // 2. Increment warehouse balance
        var balance = await _context.ItemWarehouseBalances
            .FirstOrDefaultAsync(b => b.ItemId == request.ItemId && b.WarehouseId == request.DestinationWarehouseId, cancellationToken);

        if (balance == null)
        {
            balance = new ItemWarehouseBalance
            {
                ItemId = request.ItemId,
                WarehouseId = request.DestinationWarehouseId,
                Quantity = 1m,
                AverageCost = request.PurchasePrice
            };
            _context.ItemWarehouseBalances.Add(balance);
        }
        else
        {
            // Recalculate average cost: (oldQty * oldAvg + newQty * newCost) / (oldQty + newQty)
            var oldQty = balance.Quantity > 0 ? balance.Quantity : 0;
            var newQty = oldQty + 1m;
            balance.AverageCost = ((oldQty * balance.AverageCost) + request.PurchasePrice) / newQty;
            balance.Quantity += 1m;
        }

        // 3. Create Inventory Movement (Goods Receipt)
        var movementLines = new global::System.Collections.Generic.List<InventoryMovementLine>();
        var serialLinks = new global::System.Collections.Generic.List<InventoryMovementLineSerial>();
        if (serialObj != null)
        {
            serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serialObj });
        }

        movementLines.Add(new InventoryMovementLine
        {
            ItemId = request.ItemId,
            Quantity = 1m,
            UnitCost = request.PurchasePrice,
            TotalCost = request.PurchasePrice,
            LineOrder = 1,
            SerialLinks = serialLinks
        });

        var movement = new InventoryMovement
        {
            MovementNumber = $"SLGR-{transactionNumber}",
            MovementType = MovementType.GoodsReceipt,
            Status = MovementStatus.Posted,
            MovementDate = DateTime.Today,
            Description = $"شراء جهاز مستعمل (مقايضة) - مستند رقم {transactionNumber}",
            Reference = transactionNumber,
            WarehouseId = request.DestinationWarehouseId,
            CreatedAt = DateTime.UtcNow,
            ApprovedAt = DateTime.UtcNow,
            ApprovedBy = "Trade-In Module",
            Lines = movementLines
        };
        _context.InventoryMovements.Add(movement);

        // 4. Create Transaction entity
        var transaction = new TradeInTransaction
        {
            TransactionNumber = transactionNumber,
            TransactionDate = DateTime.Today,
            CustomerId = request.CustomerId,
            ItemId = request.ItemId,
            DeviceDescription = request.DeviceDescription,
            SerialNumber = request.SerialNumber,
            DeviceCondition = request.DeviceCondition,
            PurchasePrice = request.PurchasePrice,
            SettlementType = request.SettlementType,
            DestinationWarehouseId = request.DestinationWarehouseId,
            BranchId = request.BranchId,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        // 5. Generate Accounting Entry (Draft)
        var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, DateTime.Today, cancellationToken);

        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("العملة الأساسية للنظام غير محددة.");

        var journalEntry = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = DateTime.Today,
            Description = $"قيد مقايضة جهاز مستعمل رقم {transactionNumber} من العميل {customer.NameAr}",
            Reference = transactionNumber,
            Status = JournalEntryStatus.Draft, // Draft
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = baseCurrency.Id,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow
        };

        var useTx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory";
        await using var tx = useTx ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;

        try
        {
        // Debit: Used Device Inventory Account
        var invSettings = await _context.SystemSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        int usedInvAccountId = warehouse.InventoryAccountId ?? branch.InventoryAccountId;
        if (usedInvAccountId <= 0)
        {
            var defaultInvAccStr = invSettings.GetValueOrDefault("InventoryAccountId");
            int.TryParse(defaultInvAccStr, out usedInvAccountId);
        }
        if (usedInvAccountId <= 0)
            throw new Exception("حساب المخزون الافتراضي غير محدد للفرع أو المستودع أو النظام.");

        journalEntry.Lines.Add(new JournalEntryLine
        {
            AccountId = usedInvAccountId,
            DebitAmount = request.PurchasePrice,
            CreditAmount = 0m,
            BaseDebitAmount = request.PurchasePrice,
            BaseCreditAmount = 0m,
            Description = $"إدخال جهاز مستعمل للمخزن - مستند رقم {transactionNumber}",
            LineOrder = 1
        });

        _context.JournalEntries.Add(journalEntry);
        transaction.JournalEntry = journalEntry;
        _context.TradeInTransactions.Add(transaction);

        if (request.SettlementType == "CashOut")
        {
            // Credit: Safe / Payment Method Account + create linked Draft Payment Voucher
            int paymentAccountId = 0;
            int? usedSafeId = request.SafeId;

            if (usedSafeId.HasValue)
            {
                var safeObj = await _context.Safes.FindAsync(new object[] { usedSafeId.Value }, cancellationToken)
                    ?? throw new Exception("الخزينة المحددة غير موجودة.");
                if (!safeObj.IsActive)
                    throw new Exception("الخزينة المحددة غير نشطة.");
                if (!request.IsAdmin && !string.IsNullOrEmpty(request.CurrentUserId))
                {
                    var hasAccess = await _context.UserSafes.AnyAsync(us => us.UserId == request.CurrentUserId && us.SafeId == safeObj.Id, cancellationToken);
                    if (!hasAccess)
                        throw new UnauthorizedAccessException("ليس لديك صلاحية الصرف من هذه الخزينة.");
                }
                paymentAccountId = safeObj.AccountId;
            }
            else
            {
                var cashMethod = await _context.PaymentMethods
                    .FirstOrDefaultAsync(m => m.Type == PaymentMethodType.Cash && m.IsActive, cancellationToken);

                if (cashMethod != null)
                {
                    if (cashMethod.UseIntermediaryAccount && cashMethod.IntermediaryAccountId.HasValue)
                    {
                        paymentAccountId = cashMethod.IntermediaryAccountId.Value;
                    }
                    else if (cashMethod.AccountId.HasValue)
                    {
                        paymentAccountId = cashMethod.AccountId.Value;
                        usedSafeId = cashMethod.SafeId;
                    }
                    else if (cashMethod.SafeId.HasValue)
                    {
                        var safeObj = await _context.Safes.FindAsync(new object[] { cashMethod.SafeId.Value }, cancellationToken);
                        if (safeObj != null && safeObj.IsActive)
                        {
                            paymentAccountId = safeObj.AccountId;
                            usedSafeId = safeObj.Id;
                        }
                    }
                }

                if (paymentAccountId == 0)
                {
                    IQueryable<Safe> safeQuery = _context.Safes.Where(s => s.IsActive);
                    if (!request.IsAdmin && !string.IsNullOrEmpty(request.CurrentUserId))
                        safeQuery = safeQuery.Where(s => _context.UserSafes.Any(us => us.UserId == request.CurrentUserId && us.SafeId == s.Id));

                    var generalSafe = await safeQuery.FirstOrDefaultAsync(cancellationToken);
                    if (generalSafe != null)
                    {
                        paymentAccountId = generalSafe.AccountId;
                        usedSafeId = generalSafe.Id;
                    }
                    else throw new Exception("حساب الخزينة الافتراضي غير محدد أو غير متاح للمستخدم.");
                }
            }

            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = paymentAccountId,
                DebitAmount = 0m,
                CreditAmount = request.PurchasePrice,
                BaseDebitAmount = 0m,
                BaseCreditAmount = request.PurchasePrice,
                Description = $"دفع قيمة شراء جهاز مستعمل نقداً للعميل {customer.NameAr}",
                LineOrder = 2
            });

            if (usedSafeId.HasValue)
            {
                var voucherNum = await VoucherValidationHelper.GenerateNextVoucherNumberAsync(_context, VoucherType.Payment, DateTime.Today, cancellationToken);
                var voucher = new Voucher
                {
                    VoucherNumber = voucherNum,
                    VoucherType = VoucherType.Payment,
                    VoucherDate = DateTime.Today,
                    TotalAmount = request.PurchasePrice,
                    Description = $"سند صرف مقايضة جهاز مستعمل رقم {transactionNumber} للعميل {customer.NameAr}",
                    Reference = transactionNumber,
                    PaymentMethod = Domain.Accounting.Enums.PaymentMethod.Safe,
                    AccountId = paymentAccountId,
                    SafeId = usedSafeId.Value,
                    JournalEntry = journalEntry,
                    CreatedAt = DateTime.UtcNow,
                    Lines = new global::System.Collections.Generic.List<VoucherLine>
                    {
                        new VoucherLine
                        {
                            AccountId = usedInvAccountId,
                            Amount = request.PurchasePrice,
                            Description = $"شراء جهاز مستعمل (مقايضة) رقم {transactionNumber}",
                            CustomerId = request.CustomerId
                        }
                    }
                };
                _context.Vouchers.Add(voucher);
            }
        }
        else // InvoiceOffset
        {
            // Credit: Customer Account (offsetting customer balance)
            var customerAccountId = customer.AccountId;
            if (customerAccountId == null || customerAccountId == 0)
            {
                customerAccountId = branch.CustomerReceivableAccountId;
            }
            if (customerAccountId == null || customerAccountId == 0)
            {
                var defaultCustAccStr = invSettings.GetValueOrDefault("CustomerReceivableAccountId")
                    ?? invSettings.GetValueOrDefault("DefaultCustomerAccountId");
                if (int.TryParse(defaultCustAccStr, out var id2) && id2 > 0) customerAccountId = id2;
                else throw new Exception("حساب ذمم العملاء الافتراضي غير محدد.");
            }

            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = (int)customerAccountId,
                CustomerId = request.CustomerId,
                DebitAmount = 0m,
                CreditAmount = request.PurchasePrice,
                BaseDebitAmount = 0m,
                BaseCreditAmount = request.PurchasePrice,
                Description = $"قيد مقايضة جهاز مستعمل كخصم من حساب العميل {customer.NameAr}",
                LineOrder = 2
            });

            await _context.SaveChangesAsync(cancellationToken);

            // Update balance (offsetting makes it more credit, reducing a debit balance)
            customer.Balance -= request.PurchasePrice;

            _context.CustomerLedgers.Add(new CustomerLedger
            {
                CustomerId = request.CustomerId,
                TransactionDate = DateTime.Today,
                TransactionType = "Clearing", // clearing offset
                ReferenceNumber = transactionNumber,
                ReferenceId = transaction.Id,
                Debit = 0m,
                Credit = request.PurchasePrice,
                RunningBalance = customer.Balance,
                Notes = $"شراء جهاز مستعمل (مقايضة) خصم من الفاتورة",
                CreatedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);
        return transaction.Id;
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
