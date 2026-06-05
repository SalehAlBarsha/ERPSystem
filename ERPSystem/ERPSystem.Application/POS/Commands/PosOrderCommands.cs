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
                return PosOrderCommandsHelper.MapToDto(existing);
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

        // 3. التحقق من متطلبات البيع الآجل
        if (request.Type == PosOrderType.CreditSale || request.RemainingAmount > 0)
        {
            if (!config.AllowCreditSale)
                throw new Exception("البيع الآجل غير مسموح به في إعدادات نقطة البيع هذه.");
            if (config.RequireCustomerForCredit && !request.CustomerId.HasValue)
                throw new Exception("يجب تحديد العميل عند إتمام عملية بيع آجل.");
        }

        // 4. توليد رقم الفاتورة
        var count = await _context.PosOrders.CountAsync(o => o.SessionId == request.SessionId, cancellationToken);
        var orderNumber = $"ORD-{session.SessionNumber}-{(count + 1):D4}";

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

            // التحقق من المخزون وتحديث الأرصدة
            var warehouseId = config.DefaultWarehouseId;
            var balance = await _context.ItemWarehouseBalances
                .FirstOrDefaultAsync(b => b.ItemId == reqLine.ItemId && b.WarehouseId == warehouseId, cancellationToken);

            var availableQty = (balance?.Quantity ?? 0) - (balance?.ReservedQuantity ?? 0);
            if (!config.AllowNegativeInventory && availableQty < reqLine.Quantity)
                throw new Exception($"الرصيد غير كافٍ للصنف {item.NameAr} في المستودع. المتاح: {availableQty}، المطلوب: {reqLine.Quantity}");

            // خصم الكميات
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
            // إدارة الدفعات (Batches)
            if (item.IsBatchTracked)
            {
                var batchName = "DEFAULT-BATCH"; // افتراضي إذا لم يرسل الكود
                var batch = await _context.ItemBatches
                    .FirstOrDefaultAsync(b => b.ItemId == reqLine.ItemId && b.IsActive, cancellationToken);

                if (batch != null)
                {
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
            }

            // إدارة الأرقام التسلسلية (Serials)
            var serialLinks = new List<InventoryMovementLineSerial>();
            if (item.IsSerialTracked)
            {
                // إيجاد الرقم التسلسلي وتحديث حالته
                var serial = await _context.ItemSerials
                    .FirstOrDefaultAsync(s => s.ItemId == reqLine.ItemId && s.Status == ItemSerialStatus.Available && s.WarehouseId == warehouseId, cancellationToken);

                if (serial != null)
                {
                    serial.Status = ItemSerialStatus.Issued;
                    serial.WarehouseId = null;
                    serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                }
            }

            // إنشاء سطر الفاتورة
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

            // إضافة سطر لحركة المخزن الموازية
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

        return PosOrderCommandsHelper.MapToDto(savedOrder!);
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
                return PosOrderCommandsHelper.MapToDto(existing);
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
                // إعادة تقييم التكلفة المتوسطة WAC
                var totalValue = (balance.Quantity * balance.AverageCost) + (reqLine.Quantity * originalLine.UnitCost);
                var totalQty = balance.Quantity + reqLine.Quantity;
                balance.AverageCost = totalQty > 0 ? totalValue / totalQty : 0;
                balance.Quantity = totalQty;
                balance.TotalValue = totalQty * balance.AverageCost;
            }

            int? itemBatchId = null;
            // إرجاع رصيد الدفعة
            var item = await _context.Items.FindAsync(new object[] { reqLine.ItemId }, cancellationToken);
            if (item != null && item.IsBatchTracked)
            {
                var batch = await _context.ItemBatches.FirstOrDefaultAsync(b => b.ItemId == reqLine.ItemId && b.IsActive, cancellationToken);
                if (batch != null)
                {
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
            }

            // إرجاع الرقم التسلسلي كـ متوفر
            var serialLinks = new List<InventoryMovementLineSerial>();
            if (item != null && item.IsSerialTracked)
            {
                var serial = await _context.ItemSerials
                    .FirstOrDefaultAsync(s => s.ItemId == reqLine.ItemId && s.Status == ItemSerialStatus.Issued, cancellationToken);

                if (serial != null)
                {
                    serial.Status = ItemSerialStatus.Available;
                    serial.WarehouseId = warehouseId;
                    serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                }
            }

            // إضافة بند المرتجع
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

            // بند حركة المخزن (Incoming)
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

        return PosOrderCommandsHelper.MapToDto(savedRefund!);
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

// ========================================================
// مساعد للخرائط (Mapping Helper)
// ========================================================
internal static class PosOrderCommandsHelper
{
    public static PosOrderDto MapToDto(PosOrder order)
    {
        return new PosOrderDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            SessionId = order.SessionId,
            SessionNumber = order.Session?.SessionNumber ?? string.Empty,
            CashierName = order.Session?.OpenedByUser?.FullNameAr ?? order.Session?.OpenedByUser?.Username ?? string.Empty,
            CustomerId = order.CustomerId,
            CustomerName = order.Customer?.NameAr ?? order.Customer?.NameEn,
            CustomerPhone = order.Customer?.Phone,
            OrderDate = order.OrderDate,
            SubTotal = order.SubTotal,
            DiscountAmount = order.DiscountAmount,
            DiscountPercentage = order.DiscountPercentage,
            TaxableAmount = order.TaxableAmount,
            TaxAmount = order.TaxAmount,
            TotalAmount = order.TotalAmount,
            PaidAmount = order.PaidAmount,
            ChangeAmount = order.ChangeAmount,
            RemainingAmount = order.RemainingAmount,
            Status = order.Status,
            Type = order.Type,
            OriginalOrderId = order.OriginalOrderId,
            OriginalOrderNumber = order.OriginalOrder?.OrderNumber,
            LocalId = order.LocalId,
            IsSynced = order.IsSynced,
            SyncedAt = order.SyncedAt,
            Notes = order.Notes,
            Lines = order.Lines.Select(l => new PosOrderLineDto
            {
                Id = l.Id,
                OrderId = l.OrderId,
                ItemId = l.ItemId,
                ItemCode = l.Item?.ItemCode ?? string.Empty,
                ItemNameAr = l.ItemNameAr,
                ItemBarcode = l.ItemBarcode,
                Quantity = l.Quantity,
                UnitOfMeasureId = l.UnitOfMeasureId,
                UnitOfMeasureName = l.UnitOfMeasure?.NameAr ?? string.Empty,
                UnitPrice = l.UnitPrice,
                UnitCost = l.UnitCost,
                DiscountPercentage = l.DiscountPercentage,
                DiscountAmount = l.DiscountAmount,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal,
                LineOrder = l.LineOrder,
                Notes = l.Notes,
                OriginalLineId = l.OriginalLineId,
                ReturnedQuantity = l.ReturnedQuantity
            }).ToList(),
            Payments = order.Payments.Select(p => new PosPaymentDto
            {
                Id = p.Id,
                OrderId = p.OrderId,
                OrderNumber = order.OrderNumber,
                PaymentMethodId = p.PaymentMethodId,
                PaymentMethodName = p.PaymentMethod?.NameAr ?? string.Empty,
                PaymentMethodCode = p.PaymentMethod?.Code ?? string.Empty,
                Amount = p.Amount,
                PaymentDate = p.PaymentDate,
                Reference = p.Reference,
                Type = p.Type,
                Notes = p.Notes,
                IsUnallocated = p.IsUnallocated,
                IsAllocated = p.IsAllocated
            }).ToList()
        };
    }
}
