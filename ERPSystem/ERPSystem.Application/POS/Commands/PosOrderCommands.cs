using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.POS.Commands;

// ========================================================
// 1. أمر إنشاء فاتورة مبيعات (بيع عادي أو آجل)
// ========================================================
public class CreateOrderCommand : IRequest<PosOrderDto>
{
    public int SessionId { get; set; }
    public string? LocalId { get; set; }
    public string? OrderNumber { get; set; }
    public int? WarehouseId { get; set; }
    public int? CustomerId { get; set; }
    public DateTime OrderDate { get; set; }

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ChangeAmount { get; set; }
    public decimal RemainingAmount { get; set; }

    public PosOrderType Type { get; set; }
    public string? Notes { get; set; }

    public List<CreatePosOrderLineRequest> Lines { get; set; } = new();
    public List<CreatePosPaymentRequest> Payments { get; set; } = new();
}

public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, PosOrderDto>
{
    private readonly IERPDbContext _context;
    private static readonly SemaphoreSlim _seqLock = new(1, 1);

    public CreateOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<PosOrderDto> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        // 1. منع تكرار المزامنة باستخدام LocalId
        if (!string.IsNullOrEmpty(request.LocalId))
        {
            var existing = await LoadOrderWithDetailsAsync(o => o.LocalId == request.LocalId, cancellationToken);
            if (existing != null)
                return PosOrderMapper.MapToDto(existing);
        }

        // 2. التحقق من الوردية وإعدادات نقطة البيع
        var session = await _context.PosSessions
            .Include(s => s.PosConfig).ThenInclude(c => c.Warehouses)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.Open)
            throw new Exception("الوردية ليست مفتوحة للبيع.");

        var config = session.PosConfig;

        // التحقق من المستودع المختار
        var warehouseId = config.DefaultWarehouseId;
        if (request.WarehouseId.HasValue && request.WarehouseId.Value > 0 && request.WarehouseId.Value != config.DefaultWarehouseId)
        {
            if (!config.AllowMultipleWarehouses)
                throw new Exception("تعدد المستودعات غير مفعل في إعدادات نقطة البيع هذه.");

            var isAllowedWh = config.Warehouses.Any(w => w.WarehouseId == request.WarehouseId.Value);
            if (!isAllowedWh)
                throw new Exception("المستودع المحدد غير مسموح به لنقطة البيع هذه.");

            warehouseId = request.WarehouseId.Value;
        }

        // التحقق من إعدادات الضريبة (العامة وعلى مستوى نقطة البيع)
        var enableTaxSetting = await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "EnableTax", cancellationToken);
        var systemTaxEnabled = enableTaxSetting == null || enableTaxSetting.Value == "true";
        var effectiveTaxEnabled = systemTaxEnabled && config.EnableTax;

        // 3. التحقق من متطلبات البيع الآجل والحد الائتماني الفوري (بما يشمل الفواتير غير المرحلة)
        if (request.Type == PosOrderType.CreditSale || request.RemainingAmount > 0)
        {
            if (!config.AllowCreditSale)
                throw new Exception("البيع الآجل غير مسموح به في إعدادات نقطة البيع هذه.");
            if (config.RequireCustomerForCredit && !request.CustomerId.HasValue)
                throw new Exception("يجب تحديد العميل عند إتمام عملية بيع آجل.");

            if (request.CustomerId.HasValue)
            {
                var creditCustomer = await _context.Customers.FindAsync(new object[] { request.CustomerId.Value }, cancellationToken)
                    ?? throw new Exception("العميل المحدد غير موجود.");

                if (creditCustomer.CreditLimit > 0)
                {
                    var balanceSource = await PartyBalanceService.GetBalanceSourceAsync(_context, cancellationToken);
                    decimal baseBalance = creditCustomer.Balance;
                    if (balanceSource == PartyBalanceSource.DynamicGL)
                    {
                        var dyn = await PartyBalanceService.ComputeDynamicCustomerBalancesAsync(_context, new[] { creditCustomer.Id }, cancellationToken);
                        var ob = await PartySubledgerHelper.GetDedicatedCustomerOpeningBalancesAsync(_context, new[] { creditCustomer }, DateTime.Today, null, cancellationToken);
                        baseBalance = dyn.GetValueOrDefault(creditCustomer.Id) + (ob.TryGetValue(creditCustomer.Id, out var o) ? (o.Debit - o.Credit) : 0m);
                    }

                    // إضافة المديونية المتبقية في الورديات التي لم تُرحّل بعد (Open / SoftClosed)
                    var unpostedCreditOrders = await _context.PosOrders
                        .AsNoTracking()
                        .Where(o => o.CustomerId == creditCustomer.Id
                                 && o.Type == PosOrderType.CreditSale
                                 && o.Status == PosOrderStatus.Completed
                                 && o.Session.Status != PosSessionStatus.HardClosed)
                        .SumAsync(o => o.RemainingAmount, cancellationToken);

                    var effectiveBalance = baseBalance + unpostedCreditOrders;
                    if ((effectiveBalance + request.RemainingAmount) > creditCustomer.CreditLimit)
                    {
                        throw new Exception($"لقد تجاوز العميل الحد الائتماني المسموح به ({creditCustomer.CreditLimit:N2}). المتاح حالياً: {Math.Max(0m, creditCustomer.CreditLimit - effectiveBalance):N2}.");
                    }
                }
            }
        }

        // التحقق من صحة مدفوعات المقاصة (CLEARING)
        var paymentMethodIds = request.Payments.Select(p => p.PaymentMethodId).Distinct().ToList();
        if (paymentMethodIds.Any())
        {
            var paymentMethods = await _context.PaymentMethods
                .AsNoTracking()
                .Where(pm => paymentMethodIds.Contains(pm.Id))
                .ToDictionaryAsync(pm => pm.Id, cancellationToken);

            var hasClearingPayment = request.Payments.Any(p =>
                paymentMethods.TryGetValue(p.PaymentMethodId, out var pm) &&
                pm.Code.Equals("CLEARING", StringComparison.OrdinalIgnoreCase));

            if (hasClearingPayment)
            {
                if (!request.CustomerId.HasValue)
                    throw new Exception("الدفع بالمقاصة المتقاطعة يتطلب تحديد العميل المرتبط بمورد.");

                var clearingCustomer = await _context.Customers
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value, cancellationToken)
                    ?? throw new Exception("العميل المحدد غير موجود.");

                if (!clearingCustomer.LinkedVendorId.HasValue)
                    throw new Exception("العميل المحدد غير مرتبط بأي مورد لإجراء المقاصة.");
            }
        }

        // 4. توليد رقم الفاتورة ورقم الحركة المخزنية بشكل آمن ضد التصادم
        var (orderNumber, movementNumber) = await GenerateSafeSequenceNumbersAsync(session, request.OrderNumber, "ORD", "POSGI", cancellationToken);

        var effectiveTotalAmount = effectiveTaxEnabled
            ? request.TotalAmount
            : Math.Max(0m, request.SubTotal - request.DiscountAmount);

        var effectiveTaxAmount = 0m;
        if (effectiveTaxEnabled)
        {
            effectiveTaxAmount = request.TaxAmount;
            if (effectiveTaxAmount == 0m && config.TaxInclusive && config.TaxRate > 0m && effectiveTotalAmount > 0m)
            {
                var netBeforeTax = Math.Round(effectiveTotalAmount / (1m + config.TaxRate), 3, MidpointRounding.AwayFromZero);
                effectiveTaxAmount = Math.Max(0m, effectiveTotalAmount - netBeforeTax);
            }
        }

        var taxableAmount = config.TaxInclusive
            ? Math.Max(0m, effectiveTotalAmount - effectiveTaxAmount)
            : Math.Max(0m, request.SubTotal - request.DiscountAmount);

        // 5. بناء الفاتورة
        var order = new PosOrder
        {
            OrderNumber = orderNumber,
            SessionId = request.SessionId,
            WarehouseId = warehouseId,
            CustomerId = request.CustomerId,
            OrderDate = request.OrderDate == default ? DateTime.UtcNow : request.OrderDate,
            SubTotal = request.SubTotal,
            DiscountAmount = request.DiscountAmount,
            DiscountPercentage = request.DiscountPercentage,
            TaxableAmount = taxableAmount,
            TaxAmount = effectiveTaxAmount,
            TotalAmount = effectiveTotalAmount,
            PaidAmount = request.PaidAmount,
            ChangeAmount = request.ChangeAmount,
            RemainingAmount = request.RemainingAmount,
            Status = PosOrderStatus.Completed,
            Type = request.Type,
            LocalId = request.LocalId,
            IsSynced = true,
            SyncedAt = DateTime.UtcNow,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        // 6. إضافة البنود وخصم المخزون للأصناف المتتبعة فقط
        int lineOrder = 1;
        int movementLineOrder = 1;
        var movementLines = new List<InventoryMovementLine>();

        foreach (var reqLine in request.Lines)
        {
            var item = await _context.Items
                .Include(i => i.PrimaryUOM)
                .FirstOrDefaultAsync(i => i.Id == reqLine.ItemId, cancellationToken)
                ?? throw new Exception($"الصنف ذو المعرف {reqLine.ItemId} غير موجود.");

            decimal stockMultiplier = (item.SecondaryUOMId.HasValue && reqLine.UnitOfMeasureId == item.SecondaryUOMId.Value && item.ConversionFactor > 0)
                ? item.ConversionFactor
                : 1m;
            decimal stockQuantity = reqLine.Quantity * stockMultiplier;

            var components = await _context.PriceListItemComponents
                .Where(c => c.PriceListItem.PriceListId == config.DefaultPriceListId && c.PriceListItem.ItemId == reqLine.ItemId)
                .Include(c => c.ComponentItem).ThenInclude(ci => ci.PrimaryUOM)
                .ToListAsync(cancellationToken);

            decimal unitCost = 0m;

            if (components.Any())
            {
                foreach (var c in components)
                {
                    var cBal = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == c.ComponentItemId && b.WarehouseId == warehouseId, cancellationToken);
                    var cCost = cBal?.AverageCost > 0 ? cBal.AverageCost : c.ComponentItem.CurrentCost;
                    unitCost += cCost * c.Quantity * stockMultiplier;
                }

                foreach (var component in components)
                {
                    var componentItem = component.ComponentItem;
                    var componentQty = stockQuantity * component.Quantity;
                    if (!componentItem.TrackInventory) continue;

                    var (_, compMovements) = await DeductStockForItemAsync(
                        componentItem, warehouseId, componentQty, reqLine.UnitCost,
                        config.AllowNegativeInventory, null, null,
                        $"مكون من {item.NameAr}", movementLineOrder, cancellationToken);

                    movementLines.AddRange(compMovements);
                    movementLineOrder += compMovements.Count;
                }
            }
            else if (item.TrackInventory)
            {
                var (resolvedCost, itemMovements) = await DeductStockForItemAsync(
                    item, warehouseId, stockQuantity, reqLine.UnitCost,
                    config.AllowNegativeInventory, reqLine.ItemBatchId,
                    ResolveSerialInputs(reqLine), reqLine.Notes, movementLineOrder, cancellationToken);

                unitCost = resolvedCost * stockMultiplier;
                movementLines.AddRange(itemMovements);
                movementLineOrder += itemMovements.Count;
            }
            else
            {
                // صنف خدمي أو غير متتبع مخزنياً: لا يتم فحص الرصيد أو خصم المخزون
                unitCost = item.CurrentCost > 0 ? item.CurrentCost : reqLine.UnitCost;
            }

            order.Lines.Add(new PosOrderLine
            {
                ItemId = reqLine.ItemId,
                ItemNameAr = string.IsNullOrEmpty(reqLine.ItemNameAr) ? item.NameAr : reqLine.ItemNameAr,
                ItemBarcode = reqLine.ItemBarcode ?? item.Barcode,
                Quantity = reqLine.Quantity,
                UnitOfMeasureId = reqLine.UnitOfMeasureId > 0 ? reqLine.UnitOfMeasureId : item.PrimaryUOMId,
                UnitPrice = reqLine.UnitPrice,
                UnitCost = unitCost,
                DiscountPercentage = reqLine.DiscountPercentage,
                DiscountAmount = reqLine.DiscountAmount,
                TaxAmount = effectiveTaxEnabled ? reqLine.TaxAmount : 0m,
                LineTotal = reqLine.LineTotal,
                LineOrder = lineOrder++,
                Notes = reqLine.Notes
            });
        }

        // توزيع ضريبة الرأس نسبياً على البنود إذا لم تصل مفصلة من الواجهة
        if (effectiveTaxEnabled && effectiveTaxAmount > 0 && order.Lines.Sum(l => l.TaxAmount) == 0m)
        {
            DistributeOrderTaxAcrossLines(order.Lines.ToList(), effectiveTaxAmount);
        }

        // 7. إضافة المدفوعات
        foreach (var reqPayment in request.Payments)
        {
            order.Payments.Add(new PosPayment
            {
                PaymentMethodId = reqPayment.PaymentMethodId,
                Amount = reqPayment.Amount,
                Reference = reqPayment.Reference,
                Type = reqPayment.Type,
                Notes = reqPayment.Notes,
                PaymentDate = order.OrderDate,
                SessionId = request.SessionId,
                CreatedAt = DateTime.UtcNow
            });
        }

        _context.PosOrders.Add(order);

        foreach (var serialLink in movementLines.SelectMany(ml => ml.SerialLinks))
        {
            if (serialLink.ItemSerial != null)
                serialLink.ItemSerial.LastPosOrder = order;
        }

        // 8. إنشاء حركة مخزن (GoodsIssue) فقط إذا كانت الفاتورة تحتوي على بنود متتبعة مخزنياً
        if (movementLines.Any())
        {
            var inventoryMovement = new InventoryMovement
            {
                MovementNumber = movementNumber,
                MovementType = MovementType.GoodsIssue,
                Status = MovementStatus.Posted,
                MovementDate = order.OrderDate,
                Description = $"صرف مخزني تلقائي لفاتورة نقاط البيع {orderNumber}",
                Reference = orderNumber,
                WarehouseId = warehouseId,
                CreatedAt = DateTime.UtcNow,
                ApprovedAt = DateTime.UtcNow,
                ApprovedBy = "POS System",
                Lines = movementLines
            };
            _context.InventoryMovements.Add(inventoryMovement);
        }

        await _context.SaveChangesAsync(cancellationToken);

        var savedOrder = await LoadOrderWithDetailsAsync(o => o.Id == order.Id, cancellationToken);
        return PosOrderMapper.MapToDto(savedOrder!);
    }

    private async Task<PosOrder?> LoadOrderWithDetailsAsync(Expression<Func<PosOrder, bool>> predicate, CancellationToken cancellationToken)
    {
        return await _context.PosOrders
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.Branch)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.DefaultWarehouse)
            .Include(o => o.Warehouse)
            .Include(o => o.Customer)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(predicate, cancellationToken);
    }

    private static List<string>? ResolveSerialInputs(CreatePosOrderLineRequest reqLine)
    {
        if (reqLine.SerialNumbers != null && reqLine.SerialNumbers.Any(s => !string.IsNullOrWhiteSpace(s)))
            return reqLine.SerialNumbers.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();

        if (!string.IsNullOrWhiteSpace(reqLine.Notes))
        {
            var split = reqLine.Notes.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (split.Length > 0) return split.ToList();
        }
        return null;
    }

    private async Task<(decimal UnitCost, List<InventoryMovementLine> MovementLines)> DeductStockForItemAsync(
        Item item,
        int warehouseId,
        decimal quantity,
        decimal fallbackCost,
        bool allowNegativeInventory,
        int? preferredBatchId,
        List<string>? requestedSerials,
        string? notes,
        int startLineOrder,
        CancellationToken cancellationToken)
    {
        var balance = await _context.ItemWarehouseBalances
            .FirstOrDefaultAsync(b => b.ItemId == item.Id && b.WarehouseId == warehouseId, cancellationToken);

        var availableQty = (balance?.Quantity ?? 0) - (balance?.ReservedQuantity ?? 0);
        if (!allowNegativeInventory && availableQty < quantity)
            throw new Exception($"الرصيد غير كافٍ للصنف {item.NameAr} في المستودع. المتاح: {availableQty}، المطلوب: {quantity}");

        decimal unitCost;
        if (balance == null)
        {
            unitCost = item.CurrentCost > 0 ? item.CurrentCost : fallbackCost;
            balance = new ItemWarehouseBalance
            {
                ItemId = item.Id,
                WarehouseId = warehouseId,
                Quantity = -quantity,
                AverageCost = unitCost,
                TotalValue = -quantity * unitCost
            };
            _context.ItemWarehouseBalances.Add(balance);
        }
        else
        {
            unitCost = balance.AverageCost > 0 ? balance.AverageCost : (item.CurrentCost > 0 ? item.CurrentCost : fallbackCost);
            balance.Quantity -= quantity;
            balance.TotalValue = balance.Quantity * balance.AverageCost;
        }

        // تتبع الأرقام التسلسلية (Serial Tracking)
        var serialLinks = new List<InventoryMovementLineSerial>();
        if (item.IsSerialTracked)
        {
            var requiredSerialsCount = (int)Math.Ceiling(quantity);
            List<ItemSerial> serials;

            if (requestedSerials != null && requestedSerials.Any())
            {
                if (requestedSerials.Count != requiredSerialsCount)
                    throw new Exception($"يجب تحديد {requiredSerialsCount} رقم تسلسلي للصنف {item.NameAr} (تم إدخال {requestedSerials.Count}).");

                serials = await _context.ItemSerials
                    .Where(s => s.ItemId == item.Id && s.WarehouseId == warehouseId && s.Status == ItemSerialStatus.Available && requestedSerials.Contains(s.SerialNumber))
                    .ToListAsync(cancellationToken);

                if (serials.Count != requiredSerialsCount)
                {
                    var foundSet = serials.Select(s => s.SerialNumber).ToHashSet();
                    var missing = requestedSerials.Where(r => !foundSet.Contains(r));
                    throw new Exception($"الأرقام التسلسلية التالية غير متوفرة أو غير صالحة للصنف {item.NameAr} في هذا المستودع: {string.Join(", ", missing)}");
                }
            }
            else
            {
                serials = await _context.ItemSerials
                    .Where(s => s.ItemId == item.Id && s.Status == ItemSerialStatus.Available && s.WarehouseId == warehouseId)
                    .OrderBy(s => s.Id)
                    .Take(requiredSerialsCount)
                    .ToListAsync(cancellationToken);

                if (serials.Count < requiredSerialsCount)
                    throw new Exception($"لا توجد أرقام تسلسلية كافية متوفرة للصنف {item.NameAr}. المطلوب: {requiredSerialsCount}، المتوفر: {serials.Count}");
            }

            foreach (var serial in serials)
            {
                serial.Status = ItemSerialStatus.Issued;
                serial.WarehouseId = null;
                serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
            }
        }

        var movements = new List<InventoryMovementLine>();

        // تتبع الدفعات (Batch Tracking) وفق FEFO + التقسيم على دفعات متعددة عند الحاجة
        if (item.IsBatchTracked)
        {
            var today = DateTime.Today;
            var candidateBatches = await _context.ItemBatches
                .Where(b => b.ItemId == item.Id && b.IsActive && !b.IsFrozen && (!b.ExpiryDate.HasValue || b.ExpiryDate.Value.Date >= today))
                .OrderBy(b => b.Id == preferredBatchId ? 0 : 1)
                .ThenBy(b => b.ExpiryDate ?? DateTime.MaxValue)
                .ThenBy(b => b.Id)
                .ToListAsync(cancellationToken);

            if (!candidateBatches.Any())
                throw new Exception($"لا توجد دفعة نشطة وصالحة متوفرة للصنف {item.NameAr}.");

            var batchIds = candidateBatches.Select(b => b.Id).ToList();
            var batchBalances = await _context.ItemBatchBalances
                .Where(bb => batchIds.Contains(bb.ItemBatchId) && bb.WarehouseId == warehouseId)
                .ToDictionaryAsync(bb => bb.ItemBatchId, cancellationToken);

            decimal remainingToDeduct = quantity;
            int movOrder = startLineOrder;

            foreach (var batch in candidateBatches)
            {
                if (remainingToDeduct <= 0) break;

                batchBalances.TryGetValue(batch.Id, out var bb);
                var availBatchQty = bb != null ? (bb.Quantity - bb.ReservedQuantity) : 0m;

                if (availBatchQty <= 0 && !allowNegativeInventory)
                    continue;

                var takeQty = availBatchQty > 0 ? Math.Min(remainingToDeduct, availBatchQty) : remainingToDeduct;

                if (bb == null)
                {
                    bb = new ItemBatchBalance
                    {
                        ItemBatchId = batch.Id,
                        WarehouseId = warehouseId,
                        Quantity = -takeQty,
                        ReservedQuantity = 0
                    };
                    _context.ItemBatchBalances.Add(bb);
                    batchBalances[batch.Id] = bb;
                }
                else
                {
                    bb.Quantity -= takeQty;
                }

                movements.Add(new InventoryMovementLine
                {
                    ItemId = item.Id,
                    Quantity = takeQty,
                    UnitCost = unitCost,
                    TotalCost = takeQty * unitCost,
                    LineOrder = movOrder++,
                    Notes = notes,
                    ItemBatchId = batch.Id,
                    SerialLinks = movements.Count == 0 ? serialLinks : new List<InventoryMovementLineSerial>()
                });

                remainingToDeduct -= takeQty;
            }

            if (remainingToDeduct > 0)
            {
                if (!allowNegativeInventory)
                    throw new Exception($"أرصدة الدفعات الصالحة غير كافية للصنف {item.NameAr}. المتبقي: {remainingToDeduct}");

                var fallbackBatch = candidateBatches.First();
                if (!batchBalances.TryGetValue(fallbackBatch.Id, out var fbb))
                {
                    fbb = new ItemBatchBalance { ItemBatchId = fallbackBatch.Id, WarehouseId = warehouseId, Quantity = -remainingToDeduct };
                    _context.ItemBatchBalances.Add(fbb);
                }
                else
                {
                    fbb.Quantity -= remainingToDeduct;
                }

                movements.Add(new InventoryMovementLine
                {
                    ItemId = item.Id,
                    Quantity = remainingToDeduct,
                    UnitCost = unitCost,
                    TotalCost = remainingToDeduct * unitCost,
                    LineOrder = movOrder++,
                    Notes = notes,
                    ItemBatchId = fallbackBatch.Id,
                    SerialLinks = movements.Count == 0 ? serialLinks : new List<InventoryMovementLineSerial>()
                });
            }
        }
        else
        {
            movements.Add(new InventoryMovementLine
            {
                ItemId = item.Id,
                Quantity = quantity,
                UnitCost = unitCost,
                TotalCost = quantity * unitCost,
                LineOrder = startLineOrder,
                Notes = notes,
                SerialLinks = serialLinks
            });
        }

        return (unitCost, movements);
    }

    internal static void DistributeOrderTaxAcrossLines(List<PosOrderLine> lines, decimal totalOrderTax)
    {
        if (!lines.Any() || totalOrderTax == 0m) return;
        var baseSum = lines.Sum(l => Math.Max(0m, l.LineTotal - l.DiscountAmount));
        if (baseSum <= 0m)
        {
            lines[^1].TaxAmount = totalOrderTax;
            return;
        }

        decimal allocated = 0m;
        for (int i = 0; i < lines.Count; i++)
        {
            if (i == lines.Count - 1)
            {
                lines[i].TaxAmount = totalOrderTax - allocated;
            }
            else
            {
                var weight = Math.Max(0m, lines[i].LineTotal - lines[i].DiscountAmount) / baseSum;
                var lineTax = Math.Round(totalOrderTax * weight, 4, MidpointRounding.AwayFromZero);
                lines[i].TaxAmount = lineTax;
                allocated += lineTax;
            }
        }
    }

    private async Task<(string OrderNumber, string MovementNumber)> GenerateSafeSequenceNumbersAsync(
        PosSession session, string? requestedOrderNumber, string orderPrefix, string movementPrefix, CancellationToken cancellationToken)
    {
        await _seqLock.WaitAsync(cancellationToken);
        try
        {
            var existingOrders = await _context.PosOrders
                .AsNoTracking()
                .Where(o => o.SessionId == session.Id)
                .Select(o => o.OrderNumber)
                .ToListAsync(cancellationToken);

            int maxOrderSeq = 0;
            foreach (var num in existingOrders)
            {
                var parts = num.Split('-');
                if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed) && parsed > maxOrderSeq)
                    maxOrderSeq = parsed;
            }

            int nextSeq = Math.Max(maxOrderSeq + 1, existingOrders.Count + 1);
            var orderNumber = requestedOrderNumber;

            if (string.IsNullOrWhiteSpace(orderNumber) ||
                await _context.PosOrders.AsNoTracking().AnyAsync(o => o.OrderNumber == orderNumber, cancellationToken))
            {
                do
                {
                    orderNumber = $"{orderPrefix}-{session.SessionNumber}-{nextSeq:D4}";
                    nextSeq++;
                }
                while (await _context.PosOrders.AsNoTracking().AnyAsync(o => o.OrderNumber == orderNumber, cancellationToken));
            }

            var existingMovs = await _context.InventoryMovements
                .AsNoTracking()
                .Where(m => m.MovementNumber.StartsWith($"{movementPrefix}-{session.SessionNumber}-"))
                .Select(m => m.MovementNumber)
                .ToListAsync(cancellationToken);

            int maxMovSeq = 0;
            foreach (var num in existingMovs)
            {
                var parts = num.Split('-');
                if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed) && parsed > maxMovSeq)
                    maxMovSeq = parsed;
            }

            var movSeq = Math.Max(maxMovSeq + 1, existingMovs.Count + 1);
            var movementNumber = $"{movementPrefix}-{session.SessionNumber}-{movSeq:D4}";

            return (orderNumber!, movementNumber);
        }
        finally
        {
            _seqLock.Release();
        }
    }
}

// ========================================================
// 2. أمر إرجاع فاتورة مبيعات (كاملة أو جزئية)
// ========================================================
public class CreateRefundOrderCommand : IRequest<PosOrderDto>
{
    public int SessionId { get; set; }
    public int OriginalOrderId { get; set; }
    public string? LocalId { get; set; }
    public DateTime OrderDate { get; set; }
    public string? Notes { get; set; }

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; } // المبلغ المرتجع للعميل نقداً أو بنكياً (0 إذا كان تسوية ذمة آجل)
    public decimal ChangeAmount { get; set; }

    public List<CreatePosOrderLineRequest> Lines { get; set; } = new();
    public List<CreatePosPaymentRequest> Payments { get; set; } = new();
}

public class CreateRefundOrderCommandHandler : IRequestHandler<CreateRefundOrderCommand, PosOrderDto>
{
    private readonly IERPDbContext _context;
    private static readonly SemaphoreSlim _seqLock = new(1, 1);

    public CreateRefundOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<PosOrderDto> Handle(CreateRefundOrderCommand request, CancellationToken cancellationToken)
    {
        // 1. منع التكرار
        if (!string.IsNullOrEmpty(request.LocalId))
        {
            var existing = await _context.PosOrders
                .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
                .Include(o => o.Warehouse)
                .Include(o => o.Customer)
                .Include(o => o.Lines).ThenInclude(l => l.Item)
                .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
                .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
                .FirstOrDefaultAsync(o => o.LocalId == request.LocalId, cancellationToken);

            if (existing != null)
                return PosOrderMapper.MapToDto(existing);
        }

        // 2. التحقق من الوردية الحالية
        var session = await _context.PosSessions
            .Include(s => s.PosConfig)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.Open)
            throw new Exception("الوردية ليست مفتوحة لتنفيذ مرتجع.");

        // 3. التحقق من الفاتورة الأصلية
        var originalOrder = await _context.PosOrders
            .Include(o => o.Lines)
            .Include(o => o.RefundOrders)
            .FirstOrDefaultAsync(o => o.Id == request.OriginalOrderId, cancellationToken)
            ?? throw new Exception("الفاتورة الأصلية غير موجودة.");

        if (originalOrder.Status != PosOrderStatus.Completed && originalOrder.Status != PosOrderStatus.PartiallyRefunded)
            throw new Exception("الفاتورة الأصلية ليست مكتملة أو قابلة للإرجاع.");

        // 4. التحقق من صلاحية مدة الإرجاع
        var daysLimit = session.PosConfig.RefundDaysLimit;
        if ((DateTime.UtcNow - originalOrder.OrderDate).TotalDays > daysLimit)
            throw new Exception($"تجاوزت الفاتورة الحد الأقصى للمرتجعات وهو {daysLimit} يوم.");

        // 5. توليد رقم فاتورة المرتجع بأمان
        var (refundOrderNumber, movementNumber) = await GenerateRefundNumbersAsync(session, cancellationToken);

        var warehouseId = originalOrder.WarehouseId ?? session.PosConfig.DefaultWarehouseId;

        // حساب صافي الخصم النسبي على المرتجع إن لم يمرره العميل وكان على الفاتورة الأصلية خصم إجمالي
        var effectiveDiscount = request.DiscountAmount;
        if (effectiveDiscount == 0m && originalOrder.DiscountAmount > 0m && originalOrder.SubTotal > 0m)
        {
            var ratio = Math.Min(1m, request.SubTotal / originalOrder.SubTotal);
            effectiveDiscount = Math.Round(originalOrder.DiscountAmount * ratio, 4, MidpointRounding.AwayFromZero);
        }

        var isOriginalTaxInclusive = originalOrder.TaxAmount > 0m &&
            Math.Abs(originalOrder.TotalAmount - (originalOrder.SubTotal - originalOrder.DiscountAmount)) < 0.05m;

        var effectiveTotal = request.TotalAmount;
        if (effectiveTotal <= 0m || (effectiveDiscount > request.DiscountAmount))
        {
            effectiveTotal = isOriginalTaxInclusive
                ? Math.Max(0m, request.SubTotal - effectiveDiscount)
                : Math.Max(0m, request.SubTotal - effectiveDiscount + request.TaxAmount);
        }

        // التحقق من عدم تجاوز صافي قيمة الفاتورة الأصلية المتاحة للاسترداد
        var previousRefundsSum = originalOrder.RefundOrders
            .Where(r => r.Status == PosOrderStatus.Completed)
            .Sum(r => r.TotalAmount);
        if (previousRefundsSum + effectiveTotal > originalOrder.TotalAmount + 0.05m)
            throw new Exception($"إجمالي قيمة المرتجع ({effectiveTotal:N2}) يتجاوز الرصيد المتبقي القابل للإرجاع من الفاتورة ({Math.Max(0m, originalOrder.TotalAmount - previousRefundsSum):N2}).");

        // إذا كانت الفاتورة الأصلية بيع آجل، نتحقق إن كان المبلغ المسترد يخفض ذمة العميل (Credit offset) أم يُدفع نقداً
        var paymentMethodIds = request.Payments.Select(p => p.PaymentMethodId).Distinct().ToList();
        var pmDict = paymentMethodIds.Any()
            ? await _context.PaymentMethods.AsNoTracking().Where(p => paymentMethodIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken)
            : new Dictionary<int, ERPSystem.Domain.POS.Entities.PaymentMethod>();

        var nonCreditRefundPaid = request.Payments
            .Where(p => !pmDict.TryGetValue(p.PaymentMethodId, out var pm) || pm.Type != PaymentMethodType.Credit)
            .Sum(p => p.Amount);

        decimal creditDebtReduction = 0m;
        if (originalOrder.RemainingAmount > 0m)
        {
            var requestedCreditOffset = Math.Max(0m, effectiveTotal - nonCreditRefundPaid);
            creditDebtReduction = Math.Min(originalOrder.RemainingAmount, requestedCreditOffset);
            originalOrder.RemainingAmount = Math.Max(0m, originalOrder.RemainingAmount - creditDebtReduction);
        }

        var taxableAmount = isOriginalTaxInclusive
            ? Math.Max(0m, effectiveTotal - request.TaxAmount)
            : Math.Max(0m, request.SubTotal - effectiveDiscount);

        var refundOrder = new PosOrder
        {
            OrderNumber = refundOrderNumber,
            SessionId = request.SessionId,
            WarehouseId = warehouseId,
            CustomerId = originalOrder.CustomerId,
            OrderDate = request.OrderDate == default ? DateTime.UtcNow : request.OrderDate,
            SubTotal = request.SubTotal,
            DiscountAmount = effectiveDiscount,
            DiscountPercentage = request.DiscountPercentage > 0 ? request.DiscountPercentage : (request.SubTotal > 0 ? Math.Round(effectiveDiscount / request.SubTotal * 100m, 2) : 0m),
            TaxableAmount = taxableAmount,
            TaxAmount = request.TaxAmount,
            TotalAmount = effectiveTotal,
            PaidAmount = nonCreditRefundPaid,
            ChangeAmount = request.ChangeAmount,
            RemainingAmount = creditDebtReduction, // يمثل الجزء المخصوم من ذمة الفاتورة الآجلة
            Status = PosOrderStatus.Completed,
            Type = PosOrderType.Refund,
            OriginalOrderId = request.OriginalOrderId,
            LocalId = request.LocalId,
            IsSynced = true,
            SyncedAt = DateTime.UtcNow,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        // جلب الحركة المخزنية الأصلية للفاتورة للاستعانة بسيريالاتها ودفعاتها عند الإرجاع
        var originalMovement = await _context.InventoryMovements
            .Include(m => m.Lines).ThenInclude(l => l.SerialLinks).ThenInclude(sl => sl.ItemSerial)
            .FirstOrDefaultAsync(m => m.Reference == originalOrder.OrderNumber && m.MovementType == MovementType.GoodsIssue, cancellationToken);

        int lineOrder = 1;
        int movementLineOrder = 1;
        var movementLines = new List<InventoryMovementLine>();

        // 6. التحقق من الكميات وتحديث الفاتورة الأصلية وإضافة البنود وإرجاع المخزون
        foreach (var reqLine in request.Lines)
        {
            var originalLine = originalOrder.Lines.FirstOrDefault(l => l.ItemId == reqLine.ItemId)
                ?? throw new Exception($"المنتج ذو المعرف {reqLine.ItemId} غير موجود في الفاتورة الأصلية.");

            var currentReturned = originalLine.ReturnedQuantity ?? 0m;
            if (currentReturned + reqLine.Quantity > originalLine.Quantity)
                throw new Exception($"الكمية المراد إرجاعها ({reqLine.Quantity}) أكبر من المتبقي المتاح للإرجاع ({originalLine.Quantity - currentReturned}) للصنف {originalLine.ItemNameAr}.");

            originalLine.ReturnedQuantity = currentReturned + reqLine.Quantity;

            var item = await _context.Items.FindAsync(new object[] { reqLine.ItemId }, cancellationToken);
            decimal stockMultiplier = (item != null && item.SecondaryUOMId.HasValue && reqLine.UnitOfMeasureId == item.SecondaryUOMId.Value && item.ConversionFactor > 0)
                ? item.ConversionFactor
                : 1m;
            decimal stockQuantity = reqLine.Quantity * stockMultiplier;

            var components = await _context.PriceListItemComponents
                .Where(c => c.PriceListItem.PriceListId == session.PosConfig.DefaultPriceListId && c.PriceListItem.ItemId == reqLine.ItemId)
                .Include(c => c.ComponentItem)
                .ToListAsync(cancellationToken);

            if (components.Any())
            {
                foreach (var component in components)
                {
                    var componentItem = component.ComponentItem;
                    if (!componentItem.TrackInventory) continue;

                    var componentQty = stockQuantity * component.Quantity;
                    var movLine = await RestoreStockForItemAsync(
                        componentItem, warehouseId, componentQty, componentItem.CurrentCost,
                        originalMovement, $"مرتجع مكون من {item?.NameAr}", movementLineOrder++, cancellationToken);
                    movementLines.Add(movLine);
                }
            }
            else if (item != null && item.TrackInventory)
            {
                var unitRestoreCost = stockMultiplier > 0 ? originalLine.UnitCost / stockMultiplier : originalLine.UnitCost;
                var movLine = await RestoreStockForItemAsync(
                    item, warehouseId, stockQuantity, unitRestoreCost,
                    originalMovement, reqLine.Notes, movementLineOrder++, cancellationToken);
                movementLines.Add(movLine);
            }

            // حساب الضريبة النسبية للبند المرتجع إذا لم تُرسل من الواجهة
            var lineTax = reqLine.TaxAmount;
            if (lineTax == 0m && originalLine.TaxAmount > 0m && originalLine.Quantity > 0m)
            {
                lineTax = Math.Round(originalLine.TaxAmount * (reqLine.Quantity / originalLine.Quantity), 4, MidpointRounding.AwayFromZero);
            }

            var lineDisc = reqLine.DiscountAmount;
            if (lineDisc == 0m && originalLine.DiscountAmount > 0m && originalLine.Quantity > 0m)
            {
                lineDisc = Math.Round(originalLine.DiscountAmount * (reqLine.Quantity / originalLine.Quantity), 4, MidpointRounding.AwayFromZero);
            }

            refundOrder.Lines.Add(new PosOrderLine
            {
                ItemId = reqLine.ItemId,
                ItemNameAr = originalLine.ItemNameAr,
                ItemBarcode = originalLine.ItemBarcode,
                Quantity = reqLine.Quantity,
                UnitOfMeasureId = reqLine.UnitOfMeasureId > 0 ? reqLine.UnitOfMeasureId : originalLine.UnitOfMeasureId,
                UnitPrice = reqLine.UnitPrice,
                UnitCost = originalLine.UnitCost,
                DiscountPercentage = reqLine.DiscountPercentage,
                DiscountAmount = lineDisc,
                TaxAmount = lineTax,
                LineTotal = reqLine.LineTotal,
                LineOrder = lineOrder++,
                OriginalLineId = originalLine.Id,
                Notes = reqLine.Notes
            });
        }

        if (request.TaxAmount > 0m && refundOrder.Lines.Sum(l => l.TaxAmount) == 0m)
        {
            CreateOrderCommandHandler.DistributeOrderTaxAcrossLines(refundOrder.Lines.ToList(), request.TaxAmount);
        }

        // 7. إضافة مدفوعات المرتجع (نقدي/مصرفي فقط؛ تسوية الآجل لا تسجل كدفعة نقدية خارجة)
        foreach (var reqPayment in request.Payments)
        {
            if (pmDict.TryGetValue(reqPayment.PaymentMethodId, out var pm) && pm.Type == PaymentMethodType.Credit)
                continue;

            refundOrder.Payments.Add(new PosPayment
            {
                PaymentMethodId = reqPayment.PaymentMethodId,
                Amount = reqPayment.Amount,
                Reference = reqPayment.Reference,
                Type = PosPaymentType.Refund,
                Notes = reqPayment.Notes,
                PaymentDate = refundOrder.OrderDate,
                SessionId = request.SessionId,
                CreatedAt = DateTime.UtcNow
            });
        }

        // 8. تحديث حالة الفاتورة الأصلية
        var totalOriginalQty = originalOrder.Lines.Sum(l => l.Quantity);
        var totalReturnedQty = originalOrder.Lines.Sum(l => l.ReturnedQuantity ?? 0m);

        originalOrder.Status = totalReturnedQty >= totalOriginalQty
            ? PosOrderStatus.Refunded
            : (totalReturnedQty > 0 ? PosOrderStatus.PartiallyRefunded : originalOrder.Status);

        _context.PosOrders.Add(refundOrder);

        // 9. إنشاء حركة مخزن (SalesReturn) فقط عند وجود أصناف مخزنية
        if (movementLines.Any())
        {
            var inventoryMovement = new InventoryMovement
            {
                MovementNumber = movementNumber,
                MovementType = MovementType.SalesReturn,
                Status = MovementStatus.Posted,
                MovementDate = refundOrder.OrderDate,
                Description = $"مرتجع مخزني تلقائي لفاتورة نقاط البيع {originalOrder.OrderNumber}",
                Reference = refundOrderNumber,
                WarehouseId = warehouseId,
                CreatedAt = DateTime.UtcNow,
                ApprovedAt = DateTime.UtcNow,
                ApprovedBy = "POS System",
                Lines = movementLines
            };
            _context.InventoryMovements.Add(inventoryMovement);
        }

        await _context.SaveChangesAsync(cancellationToken);

        var savedRefund = await _context.PosOrders
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.Branch)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.DefaultWarehouse)
            .Include(o => o.Warehouse)
            .Include(o => o.Customer)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(o => o.Id == refundOrder.Id, cancellationToken);

        return PosOrderMapper.MapToDto(savedRefund!);
    }

    private async Task<InventoryMovementLine> RestoreStockForItemAsync(
        Item item,
        int warehouseId,
        decimal quantity,
        decimal unitCost,
        InventoryMovement? originalMovement,
        string? notes,
        int lineOrder,
        CancellationToken cancellationToken)
    {
        var balance = await _context.ItemWarehouseBalances
            .FirstOrDefaultAsync(b => b.ItemId == item.Id && b.WarehouseId == warehouseId, cancellationToken);

        var effectiveCost = unitCost > 0 ? unitCost : (balance?.AverageCost > 0 ? balance.AverageCost : item.CurrentCost);

        if (balance == null)
        {
            balance = new ItemWarehouseBalance
            {
                ItemId = item.Id,
                WarehouseId = warehouseId,
                Quantity = quantity,
                AverageCost = effectiveCost,
                TotalValue = quantity * effectiveCost
            };
            _context.ItemWarehouseBalances.Add(balance);
        }
        else
        {
            var totalValue = (balance.Quantity * balance.AverageCost) + (quantity * effectiveCost);
            var totalQty = balance.Quantity + quantity;
            balance.AverageCost = totalQty > 0 ? totalValue / totalQty : effectiveCost;
            balance.Quantity = totalQty;
            balance.TotalValue = totalQty * balance.AverageCost;
        }

        int? itemBatchId = null;
        if (item.IsBatchTracked)
        {
            var origBatchId = originalMovement?.Lines.FirstOrDefault(l => l.ItemId == item.Id && l.ItemBatchId.HasValue)?.ItemBatchId;
            var batch = origBatchId.HasValue
                ? await _context.ItemBatches.FirstOrDefaultAsync(b => b.Id == origBatchId.Value, cancellationToken)
                : await _context.ItemBatches.FirstOrDefaultAsync(b => b.ItemId == item.Id && b.IsActive, cancellationToken);

            if (batch == null)
                throw new Exception($"لا توجد دفعة نشطة متوفرة للصنف {item.NameAr} لإرجاع البضاعة إليها.");

            var batchBalance = await _context.ItemBatchBalances
                .FirstOrDefaultAsync(bb => bb.ItemBatchId == batch.Id && bb.WarehouseId == warehouseId, cancellationToken);

            if (batchBalance == null)
            {
                _context.ItemBatchBalances.Add(new ItemBatchBalance
                {
                    ItemBatchId = batch.Id,
                    WarehouseId = warehouseId,
                    Quantity = quantity,
                    ReservedQuantity = 0
                });
            }
            else
            {
                batchBalance.Quantity += quantity;
            }
            itemBatchId = batch.Id;
        }

        var serialLinks = new List<InventoryMovementLineSerial>();
        if (item.IsSerialTracked)
        {
            var requiredSerialsCount = (int)Math.Ceiling(quantity);
            var origSerialIds = originalMovement?.Lines
                .Where(l => l.ItemId == item.Id)
                .SelectMany(l => l.SerialLinks)
                .Where(sl => sl.ItemSerial.Status == ItemSerialStatus.Issued)
                .Select(sl => sl.ItemSerialId)
                .Take(requiredSerialsCount)
                .ToList() ?? new List<int>();

            var serials = origSerialIds.Any()
                ? await _context.ItemSerials.Where(s => origSerialIds.Contains(s.Id)).ToListAsync(cancellationToken)
                : new List<ItemSerial>();

            if (serials.Count < requiredSerialsCount)
            {
                var extraNeeded = requiredSerialsCount - serials.Count;
                var existingIds = serials.Select(s => s.Id).ToList();
                var fallbackSerials = await _context.ItemSerials
                    .Where(s => s.ItemId == item.Id && s.Status == ItemSerialStatus.Issued && !existingIds.Contains(s.Id))
                    .Take(extraNeeded)
                    .ToListAsync(cancellationToken);
                serials.AddRange(fallbackSerials);
            }

            foreach (var serial in serials)
            {
                serial.Status = ItemSerialStatus.Available;
                serial.WarehouseId = warehouseId;
                serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
            }
        }

        return new InventoryMovementLine
        {
            ItemId = item.Id,
            Quantity = quantity,
            UnitCost = effectiveCost,
            TotalCost = quantity * effectiveCost,
            LineOrder = lineOrder,
            Notes = notes,
            ItemBatchId = itemBatchId,
            SerialLinks = serialLinks
        };
    }

    private async Task<(string RefundNumber, string MovementNumber)> GenerateRefundNumbersAsync(PosSession session, CancellationToken cancellationToken)
    {
        await _seqLock.WaitAsync(cancellationToken);
        try
        {
            var existingOrders = await _context.PosOrders
                .AsNoTracking()
                .Where(o => o.SessionId == session.Id)
                .Select(o => o.OrderNumber)
                .ToListAsync(cancellationToken);

            int maxSeq = 0;
            foreach (var num in existingOrders)
            {
                var parts = num.Split('-');
                if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed) && parsed > maxSeq)
                    maxSeq = parsed;
            }

            int nextSeq = Math.Max(maxSeq + 1, existingOrders.Count + 1);
            string refundNumber;
            do
            {
                refundNumber = $"REF-{session.SessionNumber}-{nextSeq:D4}";
                nextSeq++;
            }
            while (await _context.PosOrders.AsNoTracking().AnyAsync(o => o.OrderNumber == refundNumber, cancellationToken));

            var existingMovs = await _context.InventoryMovements
                .AsNoTracking()
                .Where(m => m.MovementNumber.StartsWith($"POSSR-{session.SessionNumber}-"))
                .Select(m => m.MovementNumber)
                .ToListAsync(cancellationToken);

            int maxMov = 0;
            foreach (var num in existingMovs)
            {
                var parts = num.Split('-');
                if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed) && parsed > maxMov)
                    maxMov = parsed;
            }

            var movSeq = Math.Max(maxMov + 1, existingMovs.Count + 1);
            var movNumber = $"POSSR-{session.SessionNumber}-{movSeq:D4}";
            return (refundNumber, movNumber);
        }
        finally
        {
            _seqLock.Release();
        }
    }
}

// ========================================================
// 3. أمر سداد/دفعة مستقلة لفاتورة بيع آجل قائم
// ========================================================
public class ProcessPaymentCommand : IRequest<bool>
{
    public int OrderId { get; set; }
    public int? SessionId { get; set; }
    public int PaymentMethodId { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public PosPaymentType Type { get; set; }
    public string? Notes { get; set; }
}

public class ProcessPaymentCommandHandler : IRequestHandler<ProcessPaymentCommand, bool>
{
    private readonly IERPDbContext _context;
    public ProcessPaymentCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(ProcessPaymentCommand request, CancellationToken cancellationToken)
    {
        var order = await _context.PosOrders
            .Include(o => o.Payments)
            .Include(o => o.Session)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new Exception("الفاتورة غير موجودة.");

        if (order.Status == PosOrderStatus.Cancelled)
            throw new Exception("الفاتورة ملغية ولا يمكن السداد عليها.");

        if (order.RemainingAmount <= 0 && request.Type == PosPaymentType.Payment)
            throw new Exception("الفاتورة مسددة بالكامل بالفعل.");

        // ربط الدفعة بالوردية المفتوحة الحالية لضمان ترحيلها محاسبياً
        int targetSessionId;
        if (request.SessionId.HasValue && request.SessionId.Value > 0)
        {
            var reqSession = await _context.PosSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SessionId.Value, cancellationToken)
                ?? throw new Exception("الوردية المحددة غير موجودة.");
            if (reqSession.Status != PosSessionStatus.Open)
                throw new Exception("الوردية المحددة ليست مفتوحة لتسجيل السداد.");
            targetSessionId = reqSession.Id;
        }
        else if (order.Session.Status == PosSessionStatus.Open)
        {
            targetSessionId = order.SessionId;
        }
        else
        {
            var currentOpenSession = await _context.PosSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.PosConfigId == order.Session.PosConfigId && s.Status == PosSessionStatus.Open, cancellationToken)
                ?? throw new Exception("لا توجد وردية مفتوحة حالياً لنقطة البيع لتسجيل عملية السداد.");
            targetSessionId = currentOpenSession.Id;
        }

        var payment = new PosPayment
        {
            OrderId = request.OrderId,
            PaymentMethodId = request.PaymentMethodId,
            Amount = request.Amount,
            Reference = request.Reference,
            Type = request.Type == default ? PosPaymentType.DebtCollection : request.Type,
            Notes = request.Notes,
            PaymentDate = DateTime.UtcNow,
            SessionId = targetSessionId,
            CreatedAt = DateTime.UtcNow
        };

        if (payment.Type == PosPaymentType.Payment || payment.Type == PosPaymentType.DebtCollection)
        {
            if (request.Amount > order.RemainingAmount)
                throw new Exception($"المبلغ المدفوع ({request.Amount:N2}) يتجاوز المتبقي على الفاتورة ({order.RemainingAmount:N2}).");

            order.PaidAmount += request.Amount;
            order.RemainingAmount = Math.Max(0, order.RemainingAmount - request.Amount);
        }
        else if (payment.Type == PosPaymentType.Refund)
        {
            order.PaidAmount = Math.Max(0, order.PaidAmount - request.Amount);
            order.RemainingAmount += request.Amount;
        }

        _context.PosPayments.Add(payment);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// ========================================================
// 4. أمر مزامنة الفواتير أوفلاين (Bulk Synchronization)
// ========================================================
public class SyncOfflineOrdersCommand : IRequest<List<PosOrderSyncResult>>
{
    public int SessionId { get; set; }
    public bool ReassignToOpenSession { get; set; }
    public List<CreatePosOrderRequest> Orders { get; set; } = new();
}

public class PosOrderSyncResult
{
    public string? LocalId { get; set; }
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
}

public class SyncOfflineOrdersCommandHandler : IRequestHandler<SyncOfflineOrdersCommand, List<PosOrderSyncResult>>
{
    private readonly IMediator _mediator;
    private readonly IERPDbContext _context;

    public SyncOfflineOrdersCommandHandler(IMediator mediator, IERPDbContext context)
    {
        _mediator = mediator;
        _context = context;
    }

    public async Task<List<PosOrderSyncResult>> Handle(SyncOfflineOrdersCommand request, CancellationToken cancellationToken)
    {
        var results = new List<PosOrderSyncResult>();
        int effectiveSessionId = request.SessionId;

        var session = await _context.PosSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken);

        if (session != null && session.Status != PosSessionStatus.Open && request.ReassignToOpenSession)
        {
            var openSession = await _context.PosSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.PosConfigId == session.PosConfigId && s.Status == PosSessionStatus.Open, cancellationToken);
            if (openSession != null)
            {
                effectiveSessionId = openSession.Id;
            }
        }

        foreach (var req in request.Orders)
        {
            try
            {
                var command = new CreateOrderCommand
                {
                    SessionId = effectiveSessionId,
                    LocalId = req.LocalId,
                    OrderNumber = req.OrderNumber,
                    WarehouseId = req.WarehouseId,
                    CustomerId = req.CustomerId,
                    OrderDate = req.OrderDate,
                    SubTotal = req.SubTotal,
                    DiscountAmount = req.DiscountAmount,
                    DiscountPercentage = req.DiscountPercentage,
                    TaxAmount = req.TaxAmount,
                    TotalAmount = req.TotalAmount,
                    PaidAmount = req.PaidAmount,
                    ChangeAmount = req.ChangeAmount,
                    RemainingAmount = req.RemainingAmount,
                    Type = req.Type,
                    Notes = req.Notes,
                    Lines = req.Lines,
                    Payments = req.Payments
                };

                var dto = await _mediator.Send(command, cancellationToken);
                results.Add(new PosOrderSyncResult
                {
                    LocalId = req.LocalId,
                    Id = dto.Id,
                    OrderNumber = dto.OrderNumber,
                    Success = true
                });
            }
            catch (Exception ex)
            {
                results.Add(new PosOrderSyncResult
                {
                    LocalId = req.LocalId,
                    Success = false,
                    ErrorMessage = ex.Message
                });
            }
        }

        return results;
    }
}
