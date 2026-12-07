using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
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
    public CreateOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<PosOrderDto> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        // 1. منع تكرار المزامنة باستخدام LocalId
        if (!string.IsNullOrEmpty(request.LocalId))
        {
            var existing = await _context.PosOrders
                .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
                .Include(o => o.Customer)
                .Include(o => o.Lines).ThenInclude(l => l.Item)
                .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
                .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
                .FirstOrDefaultAsync(o => o.LocalId == request.LocalId, cancellationToken);

            if (existing != null)
            {
                return PosOrderMapper.MapToDto(existing);
            }
        }

        // 2. التحقق من الوردية
        var session = await _context.PosSessions
            .Include(s => s.PosConfig)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.Open)
            throw new Exception("الوردية ليست مفتوحة للبيع.");

        var config = session.PosConfig;

        // 3. التحقق من متطلبات البيع الآجل والحد الائتماني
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

                if (creditCustomer.CreditLimit > 0 && (creditCustomer.Balance + request.RemainingAmount) > creditCustomer.CreditLimit)
                {
                    throw new Exception($"لقد تجاوز العميل الحد الائتماني المسموح به ({creditCustomer.CreditLimit:N2}). المتاح حالياً: {Math.Max(0m, creditCustomer.CreditLimit - creditCustomer.Balance):N2}.");
                }
            }
        }

        // 4. توليد رقم الفاتورة
        var count = await _context.PosOrders.CountAsync(o => o.SessionId == request.SessionId, cancellationToken);
        var orderNumber = request.OrderNumber;
        if (string.IsNullOrEmpty(orderNumber))
        {
            orderNumber = $"ORD-{session.SessionNumber}-{(count + 1):D4}";
        }

        // 5. بناء الفاتورة
        var order = new PosOrder
        {
            OrderNumber = orderNumber,
            SessionId = request.SessionId,
            CustomerId = request.CustomerId,
            OrderDate = request.OrderDate == default ? DateTime.UtcNow : request.OrderDate,
            SubTotal = request.SubTotal,
            DiscountAmount = request.DiscountAmount,
            DiscountPercentage = request.DiscountPercentage,
            TaxableAmount = request.SubTotal - request.DiscountAmount,
            TaxAmount = request.TaxAmount,
            TotalAmount = request.TotalAmount,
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

        // 6. إضافة البنود وخصم المخزون
        int lineOrder = 1;
        var movementLines = new List<InventoryMovementLine>();

        foreach (var reqLine in request.Lines)
        {
            var item = await _context.Items.FindAsync(new object[] { reqLine.ItemId }, cancellationToken)
                ?? throw new Exception($"الصنف ذو المعرف {reqLine.ItemId} غير موجود.");

            var warehouseId = config.DefaultWarehouseId;
            var components = await _context.PriceListItemComponents
                .Where(c => c.PriceListItem.PriceListId == config.DefaultPriceListId && c.PriceListItem.ItemId == reqLine.ItemId)
                .Include(c => c.ComponentItem)
                    .ThenInclude(ci => ci.PrimaryUOM)
                .ToListAsync(cancellationToken);

            decimal parentUnitCost = 0;

            if (components.Any())
            {
                // 1. حساب تكلفة الصنف الأب بناءً على متوسط تكلفة مكوناته
                foreach (var c in components)
                {
                    var cBal = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == c.ComponentItemId && b.WarehouseId == warehouseId, cancellationToken);
                    var cCost = cBal?.AverageCost > 0 ? cBal.AverageCost : c.ComponentItem.CurrentCost;
                    parentUnitCost += cCost * c.Quantity;
                }

                // 2. خصم المخزون لكل مكون
                foreach (var component in components)
                {
                    var componentItem = component.ComponentItem;
                    var componentQty = reqLine.Quantity * component.Quantity;

                    var balance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == component.ComponentItemId && b.WarehouseId == warehouseId, cancellationToken);

                    var availableQty = (balance?.Quantity ?? 0) - (balance?.ReservedQuantity ?? 0);
                    if (!config.AllowNegativeInventory && availableQty < componentQty)
                        throw new Exception($"الرصيد غير كافٍ للمكون {componentItem.NameAr} (المكون لـ {item.NameAr}) في المستودع. المتاح: {availableQty}، المطلوب: {componentQty}");

                    if (balance == null)
                    {
                        balance = new ItemWarehouseBalance
                        {
                            ItemId = component.ComponentItemId,
                            WarehouseId = warehouseId,
                            Quantity = -componentQty,
                            AverageCost = componentItem.CurrentCost > 0 ? componentItem.CurrentCost : 0,
                            TotalValue = -componentQty * (componentItem.CurrentCost > 0 ? componentItem.CurrentCost : 0)
                        };
                        _context.ItemWarehouseBalances.Add(balance);
                    }
                    else
                    {
                        balance.Quantity -= componentQty;
                        balance.TotalValue = balance.Quantity * balance.AverageCost;
                    }

                    int? itemBatchId = null;
                    if (componentItem.IsBatchTracked)
                    {
                        var batch = await _context.ItemBatches
                            .FirstOrDefaultAsync(b => b.ItemId == component.ComponentItemId && b.IsActive, cancellationToken)
                            ?? throw new Exception($"لا توجد دفعة نشطة متوفرة للمكون {componentItem.NameAr}.");

                        if (batch.IsFrozen)
                            throw new Exception($"الدفعة {batch.BatchNumber} للمكون {componentItem.NameAr} مجمدة.");
                        
                        var batchBalance = await _context.ItemBatchBalances
                            .FirstOrDefaultAsync(bb => bb.ItemBatchId == batch.Id && bb.WarehouseId == warehouseId, cancellationToken);

                        if (batchBalance == null)
                        {
                            batchBalance = new ItemBatchBalance
                            {
                                ItemBatchId = batch.Id,
                                WarehouseId = warehouseId,
                                Quantity = -componentQty,
                                ReservedQuantity = 0
                            };
                            _context.ItemBatchBalances.Add(batchBalance);
                        }
                        else
                        {
                            if (!config.AllowNegativeInventory && batchBalance.Quantity < componentQty)
                                throw new Exception($"رصيد الدفعة {batch.BatchNumber} غير كافٍ للمكون {componentItem.NameAr}.");
                            batchBalance.Quantity -= componentQty;
                        }
                        itemBatchId = batch.Id;
                    }

                    var serialLinks = new List<InventoryMovementLineSerial>();
                    if (componentItem.IsSerialTracked)
                    {
                        var requiredSerialsCount = (int)componentQty;
                        var serials = await _context.ItemSerials
                            .Where(s => s.ItemId == component.ComponentItemId && s.Status == ItemSerialStatus.Available && s.WarehouseId == warehouseId)
                            .Take(requiredSerialsCount)
                            .ToListAsync(cancellationToken);

                        if (serials.Count < requiredSerialsCount)
                            throw new Exception($"لا توجد أرقام تسلسلية كافية متوفرة للمكون {componentItem.NameAr}. المطلوب: {requiredSerialsCount}، المتوفر: {serials.Count}");

                        foreach (var serial in serials)
                        {
                            serial.Status = ItemSerialStatus.Issued;
                            serial.WarehouseId = null;
                            serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                        }
                    }

                    movementLines.Add(new InventoryMovementLine
                    {
                        ItemId = component.ComponentItemId,
                        Quantity = componentQty,
                        UnitCost = balance.AverageCost > 0 ? balance.AverageCost : componentItem.CurrentCost,
                        TotalCost = componentQty * (balance.AverageCost > 0 ? balance.AverageCost : componentItem.CurrentCost),
                        LineOrder = lineOrder++,
                        Notes = $"مكون من {item.NameAr}",
                        ItemBatchId = itemBatchId,
                        SerialLinks = serialLinks
                    });
                }

                // إضافة بند الفاتورة للأب
                var line = new PosOrderLine
                {
                    ItemId = reqLine.ItemId,
                    ItemNameAr = string.IsNullOrEmpty(reqLine.ItemNameAr) ? item.NameAr : reqLine.ItemNameAr,
                    ItemBarcode = reqLine.ItemBarcode ?? item.Barcode,
                    Quantity = reqLine.Quantity,
                    UnitOfMeasureId = reqLine.UnitOfMeasureId,
                    UnitPrice = reqLine.UnitPrice,
                    UnitCost = parentUnitCost,
                    DiscountPercentage = reqLine.DiscountPercentage,
                    DiscountAmount = reqLine.DiscountAmount,
                    TaxAmount = reqLine.TaxAmount,
                    LineTotal = reqLine.LineTotal,
                    LineOrder = lineOrder++,
                    Notes = reqLine.Notes
                };
                order.Lines.Add(line);
            }
            else
            {
                // المنطق الأصلي للصنف نفسه (الأب ليس له مكونات)
                var balance = await _context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == reqLine.ItemId && b.WarehouseId == warehouseId, cancellationToken);

                var availableQty = (balance?.Quantity ?? 0) - (balance?.ReservedQuantity ?? 0);
                if (!config.AllowNegativeInventory && availableQty < reqLine.Quantity)
                    throw new Exception($"الرصيد غير كافٍ للصنف {item.NameAr} في المستودع. المتاح: {availableQty}، المطلوب: {reqLine.Quantity}");

                if (balance == null)
                {
                    balance = new ItemWarehouseBalance
                    {
                        ItemId = reqLine.ItemId,
                        WarehouseId = warehouseId,
                        Quantity = -reqLine.Quantity,
                        AverageCost = item.CurrentCost > 0 ? item.CurrentCost : reqLine.UnitCost,
                        TotalValue = -reqLine.Quantity * (item.CurrentCost > 0 ? item.CurrentCost : reqLine.UnitCost)
                    };
                    _context.ItemWarehouseBalances.Add(balance);
                }
                else
                {
                    balance.Quantity -= reqLine.Quantity;
                    balance.TotalValue = balance.Quantity * balance.AverageCost;
                }

                int? itemBatchId = null;
                if (item.IsBatchTracked)
                {
                    var batch = await _context.ItemBatches
                        .FirstOrDefaultAsync(b => b.ItemId == reqLine.ItemId && b.IsActive, cancellationToken)
                        ?? throw new Exception($"لا توجد دفعة نشطة متوفرة للصنف {item.NameAr}.");

                    if (batch.IsFrozen)
                        throw new Exception($"الدفعة {batch.BatchNumber} للصنف {item.NameAr} مجمدة.");
                    
                    var batchBalance = await _context.ItemBatchBalances
                        .FirstOrDefaultAsync(bb => bb.ItemBatchId == batch.Id && bb.WarehouseId == warehouseId, cancellationToken);

                    if (batchBalance == null)
                    {
                        batchBalance = new ItemBatchBalance
                        {
                            ItemBatchId = batch.Id,
                            WarehouseId = warehouseId,
                            Quantity = -reqLine.Quantity,
                            ReservedQuantity = 0
                        };
                        _context.ItemBatchBalances.Add(batchBalance);
                    }
                    else
                    {
                        if (!config.AllowNegativeInventory && batchBalance.Quantity < reqLine.Quantity)
                            throw new Exception($"رصيد الدفعة {batch.BatchNumber} غير كافٍ للصنف {item.NameAr}.");
                        batchBalance.Quantity -= reqLine.Quantity;
                    }
                    itemBatchId = batch.Id;
                }

                var serialLinks = new List<InventoryMovementLineSerial>();
                if (item.IsSerialTracked)
                {
                    var requiredSerialsCount = (int)reqLine.Quantity;
                    var serials = await _context.ItemSerials
                        .Where(s => s.ItemId == reqLine.ItemId && s.Status == ItemSerialStatus.Available && s.WarehouseId == warehouseId)
                        .Take(requiredSerialsCount)
                        .ToListAsync(cancellationToken);

                    if (serials.Count < requiredSerialsCount)
                        throw new Exception($"لا توجد أرقام تسلسلية كافية متوفرة للصنف {item.NameAr}. المطلوب: {requiredSerialsCount}، المتوفر: {serials.Count}");

                    foreach (var serial in serials)
                    {
                        serial.Status = ItemSerialStatus.Issued;
                        serial.WarehouseId = null;
                        serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                    }
                }

                var line = new PosOrderLine
                {
                    ItemId = reqLine.ItemId,
                    ItemNameAr = string.IsNullOrEmpty(reqLine.ItemNameAr) ? item.NameAr : reqLine.ItemNameAr,
                    ItemBarcode = reqLine.ItemBarcode ?? item.Barcode,
                    Quantity = reqLine.Quantity,
                    UnitOfMeasureId = reqLine.UnitOfMeasureId,
                    UnitPrice = reqLine.UnitPrice,
                    UnitCost = balance.AverageCost > 0 ? balance.AverageCost : reqLine.UnitCost,
                    DiscountPercentage = reqLine.DiscountPercentage,
                    DiscountAmount = reqLine.DiscountAmount,
                    TaxAmount = reqLine.TaxAmount,
                    LineTotal = reqLine.LineTotal,
                    LineOrder = lineOrder++,
                    Notes = reqLine.Notes
                };
                order.Lines.Add(line);

                movementLines.Add(new InventoryMovementLine
                {
                    ItemId = reqLine.ItemId,
                    Quantity = reqLine.Quantity,
                    UnitCost = line.UnitCost,
                    TotalCost = reqLine.Quantity * line.UnitCost,
                    LineOrder = line.LineOrder,
                    Notes = reqLine.Notes,
                    ItemBatchId = itemBatchId,
                    SerialLinks = serialLinks
                });
            }
        }

        // 7. إضافة المدفوعات
        foreach (var reqPayment in request.Payments)
        {
            var payment = new PosPayment
            {
                PaymentMethodId = reqPayment.PaymentMethodId,
                Amount = reqPayment.Amount,
                Reference = reqPayment.Reference,
                Type = reqPayment.Type,
                Notes = reqPayment.Notes,
                PaymentDate = order.OrderDate,
                SessionId = request.SessionId,
                CreatedAt = DateTime.UtcNow
            };
            order.Payments.Add(payment);
        }

        // 8. إنشاء حركة مخزن (GoodsIssue) لتوثيق الصرف المخزني للفاتورة
        var movementNumber = $"POSGI-{session.SessionNumber}-{(count + 1):D4}";
        var inventoryMovement = new InventoryMovement
        {
            MovementNumber = movementNumber,
            MovementType = MovementType.GoodsIssue,
            Status = MovementStatus.Posted,
            MovementDate = order.OrderDate,
            Description = $"صرف مخزني تلقائي لفاتورة نقاط البيع {orderNumber}",
            Reference = orderNumber,
            WarehouseId = config.DefaultWarehouseId,
            CreatedAt = DateTime.UtcNow,
            ApprovedAt = DateTime.UtcNow,
            ApprovedBy = "POS System",
            Lines = movementLines
        };

        _context.PosOrders.Add(order);
        _context.InventoryMovements.Add(inventoryMovement);

        await _context.SaveChangesAsync(cancellationToken);

        // جلب الكائن كاملاً بعد الحفظ مع العلاقات لضمان ملء الـ DTO بشكل صحيح
        var savedOrder = await _context.PosOrders
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Customer)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(o => o.Id == order.Id, cancellationToken);

        return PosOrderMapper.MapToDto(savedOrder!);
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
    public decimal PaidAmount { get; set; } // المبلغ المرتجع للعميل نقداً أو للكريدت
    public decimal ChangeAmount { get; set; }

    public List<CreatePosOrderLineRequest> Lines { get; set; } = new();
    public List<CreatePosPaymentRequest> Payments { get; set; } = new();
}

public class CreateRefundOrderCommandHandler : IRequestHandler<CreateRefundOrderCommand, PosOrderDto>
{
    private readonly IERPDbContext _context;
    public CreateRefundOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<PosOrderDto> Handle(CreateRefundOrderCommand request, CancellationToken cancellationToken)
    {
        // 1. منع التكرار
        if (!string.IsNullOrEmpty(request.LocalId))
        {
            var existing = await _context.PosOrders
                .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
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
            .FirstOrDefaultAsync(o => o.Id == request.OriginalOrderId, cancellationToken)
            ?? throw new Exception("الفاتورة الأصلية غير موجودة.");

        if (originalOrder.Status != PosOrderStatus.Completed && originalOrder.Status != PosOrderStatus.PartiallyRefunded)
            throw new Exception("الفاتورة الأصلية ليست مكتملة أو قابلة للإرجاع.");

        // 4. التحقق من صلاحية مدة الإرجاع
        var daysLimit = session.PosConfig.RefundDaysLimit;
        if ((DateTime.UtcNow - originalOrder.OrderDate).TotalDays > daysLimit)
            throw new Exception($"تجاوزت الفاتورة الحد الأقصى للمرتجعات وهو {daysLimit} يوم.");

        // 5. توليد رقم فاتورة المرتجع
        var count = await _context.PosOrders.CountAsync(o => o.SessionId == request.SessionId, cancellationToken);
        var refundOrderNumber = $"REF-{session.SessionNumber}-{(count + 1):D4}";

        var refundOrder = new PosOrder
        {
            OrderNumber = refundOrderNumber,
            SessionId = request.SessionId,
            CustomerId = originalOrder.CustomerId,
            OrderDate = request.OrderDate == default ? DateTime.UtcNow : request.OrderDate,
            SubTotal = request.SubTotal,
            DiscountAmount = request.DiscountAmount,
            DiscountPercentage = request.DiscountPercentage,
            TaxableAmount = request.SubTotal - request.DiscountAmount,
            TaxAmount = request.TaxAmount,
            TotalAmount = request.TotalAmount,
            PaidAmount = request.PaidAmount,
            ChangeAmount = request.ChangeAmount,
            RemainingAmount = 0, // لا يتبقى ذمم على المرتجع
            Status = PosOrderStatus.Completed,
            Type = PosOrderType.Refund,
            OriginalOrderId = request.OriginalOrderId,
            LocalId = request.LocalId,
            IsSynced = true,
            SyncedAt = DateTime.UtcNow,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        var warehouseId = session.PosConfig.DefaultWarehouseId;
        int lineOrder = 1;
        var movementLines = new List<InventoryMovementLine>();

        // 6. التحقق من الكميات وتحديث الفاتورة الأصلية وإضافة البنود وإرجاع المخزون
        foreach (var reqLine in request.Lines)
        {
            var originalLine = originalOrder.Lines.FirstOrDefault(l => l.ItemId == reqLine.ItemId)
                ?? throw new Exception($"المنتج ذو المعرف {reqLine.ItemId} غير موجود في الفاتورة الأصلية.");

            var currentReturned = originalLine.ReturnedQuantity ?? 0m;
            if (currentReturned + reqLine.Quantity > originalLine.Quantity)
                throw new Exception($"الكمية المراد إرجاعها ({reqLine.Quantity}) أكبر من المتبقي المتاح للإرجاع ({originalLine.Quantity - currentReturned}) للصنف {originalLine.ItemNameAr}.");

            // تحديث الكمية المرتجعة في السطر الأصلي
            originalLine.ReturnedQuantity = currentReturned + reqLine.Quantity;

            // إرجاع المخزن وتعديل التكلفة المتوسطة
            var components = await _context.PriceListItemComponents
                .Where(c => c.PriceListItem.PriceListId == session.PosConfig.DefaultPriceListId && c.PriceListItem.ItemId == reqLine.ItemId)
                .Include(c => c.ComponentItem)
                .ToListAsync(cancellationToken);

            var item = await _context.Items.FindAsync(new object[] { reqLine.ItemId }, cancellationToken);

            if (components.Any())
            {
                foreach (var component in components)
                {
                    var componentItem = component.ComponentItem;
                    var componentQty = reqLine.Quantity * component.Quantity;

                    var compBalance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == component.ComponentItemId && b.WarehouseId == warehouseId, cancellationToken);
                    
                    var componentUnitCost = compBalance?.AverageCost > 0 ? compBalance.AverageCost : componentItem.CurrentCost;

                    if (compBalance == null)
                    {
                        compBalance = new ItemWarehouseBalance
                        {
                            ItemId = component.ComponentItemId,
                            WarehouseId = warehouseId,
                            Quantity = componentQty,
                            AverageCost = componentUnitCost,
                            TotalValue = componentQty * componentUnitCost
                        };
                        _context.ItemWarehouseBalances.Add(compBalance);
                    }
                    else
                    {
                        var totalValue = (compBalance.Quantity * compBalance.AverageCost) + (componentQty * componentUnitCost);
                        var totalQty = compBalance.Quantity + componentQty;
                        compBalance.AverageCost = totalQty > 0 ? totalValue / totalQty : 0;
                        compBalance.Quantity = totalQty;
                        compBalance.TotalValue = totalQty * compBalance.AverageCost;
                    }

                    int? itemBatchId = null;
                    if (componentItem.IsBatchTracked)
                    {
                        var batch = await _context.ItemBatches.FirstOrDefaultAsync(b => b.ItemId == component.ComponentItemId && b.IsActive, cancellationToken)
                            ?? throw new Exception($"لا توجد دفعة نشطة متوفرة للمكون {componentItem.NameAr} لإرجاع البضاعة إليها.");
                        
                        var batchBalance = await _context.ItemBatchBalances
                            .FirstOrDefaultAsync(bb => bb.ItemBatchId == batch.Id && bb.WarehouseId == warehouseId, cancellationToken);

                        if (batchBalance == null)
                        {
                            batchBalance = new ItemBatchBalance
                            {
                                ItemBatchId = batch.Id,
                                WarehouseId = warehouseId,
                                Quantity = componentQty,
                                ReservedQuantity = 0
                            };
                            _context.ItemBatchBalances.Add(batchBalance);
                        }
                        else
                        {
                            batchBalance.Quantity += componentQty;
                        }
                        itemBatchId = batch.Id;
                    }

                    var serialLinks = new List<InventoryMovementLineSerial>();
                    if (componentItem.IsSerialTracked)
                    {
                        var requiredSerialsCount = (int)componentQty;
                        var serials = await _context.ItemSerials
                            .Where(s => s.ItemId == component.ComponentItemId && s.Status == ItemSerialStatus.Issued)
                            .Take(requiredSerialsCount)
                            .ToListAsync(cancellationToken);

                        foreach (var serial in serials)
                        {
                            serial.Status = ItemSerialStatus.Available;
                            serial.WarehouseId = warehouseId;
                            serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                        }
                    }

                    movementLines.Add(new InventoryMovementLine
                    {
                        ItemId = component.ComponentItemId,
                        Quantity = componentQty,
                        UnitCost = compBalance.AverageCost > 0 ? compBalance.AverageCost : componentUnitCost,
                        TotalCost = componentQty * (compBalance.AverageCost > 0 ? compBalance.AverageCost : componentUnitCost),
                        LineOrder = lineOrder++,
                        Notes = $"مرتجع مكون من {item?.NameAr}",
                        ItemBatchId = itemBatchId,
                        SerialLinks = serialLinks
                    });
                }

                var line = new PosOrderLine
                {
                    ItemId = reqLine.ItemId,
                    ItemNameAr = originalLine.ItemNameAr,
                    ItemBarcode = originalLine.ItemBarcode,
                    Quantity = reqLine.Quantity,
                    UnitOfMeasureId = reqLine.UnitOfMeasureId,
                    UnitPrice = reqLine.UnitPrice,
                    UnitCost = originalLine.UnitCost,
                    DiscountPercentage = reqLine.DiscountPercentage,
                    DiscountAmount = reqLine.DiscountAmount,
                    TaxAmount = reqLine.TaxAmount,
                    LineTotal = reqLine.LineTotal,
                    LineOrder = lineOrder++,
                    OriginalLineId = originalLine.Id,
                    Notes = reqLine.Notes
                };
                refundOrder.Lines.Add(line);
            }
            else
            {
                var balance = await _context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == reqLine.ItemId && b.WarehouseId == warehouseId, cancellationToken);

                if (balance == null)
                {
                    balance = new ItemWarehouseBalance
                    {
                        ItemId = reqLine.ItemId,
                        WarehouseId = warehouseId,
                        Quantity = reqLine.Quantity,
                        AverageCost = originalLine.UnitCost,
                        TotalValue = reqLine.Quantity * originalLine.UnitCost
                    };
                    _context.ItemWarehouseBalances.Add(balance);
                }
                else
                {
                    var totalValue = (balance.Quantity * balance.AverageCost) + (reqLine.Quantity * originalLine.UnitCost);
                    var totalQty = balance.Quantity + reqLine.Quantity;
                    balance.AverageCost = totalQty > 0 ? totalValue / totalQty : 0;
                    balance.Quantity = totalQty;
                    balance.TotalValue = totalQty * balance.AverageCost;
                }

                int? itemBatchId = null;
                if (item != null && item.IsBatchTracked)
                {
                    var batch = await _context.ItemBatches.FirstOrDefaultAsync(b => b.ItemId == reqLine.ItemId && b.IsActive, cancellationToken)
                        ?? throw new Exception($"لا توجد دفعة نشطة متوفرة للصنف {item.NameAr} لإرجاع البضاعة إليها.");
                    
                    var batchBalance = await _context.ItemBatchBalances
                        .FirstOrDefaultAsync(bb => bb.ItemBatchId == batch.Id && bb.WarehouseId == warehouseId, cancellationToken);

                    if (batchBalance == null)
                    {
                        batchBalance = new ItemBatchBalance
                        {
                            ItemBatchId = batch.Id,
                            WarehouseId = warehouseId,
                            Quantity = reqLine.Quantity,
                            ReservedQuantity = 0
                        };
                        _context.ItemBatchBalances.Add(batchBalance);
                    }
                    else
                    {
                        batchBalance.Quantity += reqLine.Quantity;
                    }
                    itemBatchId = batch.Id;
                }

                var serialLinks = new List<InventoryMovementLineSerial>();
                if (item != null && item.IsSerialTracked)
                {
                    var requiredSerialsCount = (int)reqLine.Quantity;
                    var serials = await _context.ItemSerials
                        .Where(s => s.ItemId == reqLine.ItemId && s.Status == ItemSerialStatus.Issued)
                        .Take(requiredSerialsCount)
                        .ToListAsync(cancellationToken);

                    foreach (var serial in serials)
                    {
                        serial.Status = ItemSerialStatus.Available;
                        serial.WarehouseId = warehouseId;
                        serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                    }
                }

                var line = new PosOrderLine
                {
                    ItemId = reqLine.ItemId,
                    ItemNameAr = originalLine.ItemNameAr,
                    ItemBarcode = originalLine.ItemBarcode,
                    Quantity = reqLine.Quantity,
                    UnitOfMeasureId = reqLine.UnitOfMeasureId,
                    UnitPrice = reqLine.UnitPrice,
                    UnitCost = originalLine.UnitCost,
                    DiscountPercentage = reqLine.DiscountPercentage,
                    DiscountAmount = reqLine.DiscountAmount,
                    TaxAmount = reqLine.TaxAmount,
                    LineTotal = reqLine.LineTotal,
                    LineOrder = lineOrder++,
                    OriginalLineId = originalLine.Id,
                    Notes = reqLine.Notes
                };
                refundOrder.Lines.Add(line);

                movementLines.Add(new InventoryMovementLine
                {
                    ItemId = reqLine.ItemId,
                    Quantity = reqLine.Quantity,
                    UnitCost = line.UnitCost,
                    TotalCost = reqLine.Quantity * line.UnitCost,
                    LineOrder = line.LineOrder,
                    Notes = reqLine.Notes,
                    ItemBatchId = itemBatchId,
                    SerialLinks = serialLinks
                });
            }
        }

        // 7. إضافة مدفوعات المرتجع (الخارجة من الصندوق)
        foreach (var reqPayment in request.Payments)
        {
            var payment = new PosPayment
            {
                PaymentMethodId = reqPayment.PaymentMethodId,
                Amount = reqPayment.Amount,
                Reference = reqPayment.Reference,
                Type = PosPaymentType.Refund,
                Notes = reqPayment.Notes,
                PaymentDate = refundOrder.OrderDate,
                SessionId = request.SessionId,
                CreatedAt = DateTime.UtcNow
            };
            refundOrder.Payments.Add(payment);
        }

        // 8. تحديث حالة الفاتورة الأصلية
        var totalOriginalQty = originalOrder.Lines.Sum(l => l.Quantity);
        var totalReturnedQty = originalOrder.Lines.Sum(l => l.ReturnedQuantity ?? 0m);

        if (totalReturnedQty >= totalOriginalQty)
            originalOrder.Status = PosOrderStatus.Refunded;
        else if (totalReturnedQty > 0)
            originalOrder.Status = PosOrderStatus.PartiallyRefunded;

        // 9. إنشاء حركة مخزن (SalesReturn) لتوثيق المرتجع المخزني
        var movementNumber = $"POSSR-{session.SessionNumber}-{(count + 1):D4}";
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

        _context.PosOrders.Add(refundOrder);
        _context.InventoryMovements.Add(inventoryMovement);

        await _context.SaveChangesAsync(cancellationToken);

        var savedRefund = await _context.PosOrders
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Customer)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(o => o.Id == refundOrder.Id, cancellationToken);

        return PosOrderMapper.MapToDto(savedRefund!);
    }
}

// ========================================================
// 3. أمر سداد/دفعة مستقلة لفاتورة بيع آجل قائم
// ========================================================
public class ProcessPaymentCommand : IRequest<bool>
{
    public int OrderId { get; set; }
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
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new Exception("الفاتورة غير موجودة.");

        if (order.Status == PosOrderStatus.Cancelled)
            throw new Exception("الفاتورة ملغية ولا يمكن السداد عليها.");

        if (order.RemainingAmount <= 0 && request.Type == PosPaymentType.Payment)
            throw new Exception("الفاتورة مسددة بالكامل بالفعل.");

        var payment = new PosPayment
        {
            OrderId = request.OrderId,
            PaymentMethodId = request.PaymentMethodId,
            Amount = request.Amount,
            Reference = request.Reference,
            Type = request.Type,
            Notes = request.Notes,
            PaymentDate = DateTime.UtcNow,
            SessionId = order.SessionId,
            CreatedAt = DateTime.UtcNow
        };

        if (request.Type == PosPaymentType.Payment || request.Type == PosPaymentType.DebtCollection)
        {
            order.PaidAmount += request.Amount;
            order.RemainingAmount = Math.Max(0, order.RemainingAmount - request.Amount);
        }
        else if (request.Type == PosPaymentType.Refund)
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
    public SyncOfflineOrdersCommandHandler(IMediator mediator) => _mediator = mediator;

    public async Task<List<PosOrderSyncResult>> Handle(SyncOfflineOrdersCommand request, CancellationToken cancellationToken)
    {
        var results = new List<PosOrderSyncResult>();

        foreach (var req in request.Orders)
        {
            try
            {
                // تحويل طلب المزامنة الفردي إلى CreateOrderCommand
                var command = new CreateOrderCommand
                {
                    SessionId = request.SessionId,
                    LocalId = req.LocalId,
                    OrderNumber = req.OrderNumber,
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


