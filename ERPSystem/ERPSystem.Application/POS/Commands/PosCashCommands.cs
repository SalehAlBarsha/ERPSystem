using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.POS.Commands;

// ========================================================
// 1. أمر تسجيل حركة نقدية (إدخال عهدة، مصروفات، نثريات)
// ========================================================
public class RecordCashMovementCommand : IRequest<PosCashMovementDto>
{
    public int SessionId { get; set; }
    public PosCashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public int PerformedByUserId { get; set; }
}

public class RecordCashMovementCommandHandler : IRequestHandler<RecordCashMovementCommand, PosCashMovementDto>
{
    private readonly IERPDbContext _context;
    public RecordCashMovementCommandHandler(IERPDbContext context) => _context = context;

    public async Task<PosCashMovementDto> Handle(RecordCashMovementCommand request, CancellationToken cancellationToken)
    {
        var session = await _context.PosSessions
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.Open)
            throw new Exception("الوردية ليست مفتوحة لتنفيذ حركات نقدية.");

        if (request.Amount <= 0)
            throw new Exception("المبلغ يجب أن يكون أكبر من الصفر.");

        var movement = new PosCashMovement
        {
            SessionId = request.SessionId,
            Type = request.Type,
            Amount = request.Amount,
            Reason = request.Reason,
            Reference = request.Reference,
            Notes = request.Notes,
            MovementDate = DateTime.UtcNow,
            PerformedByUserId = request.PerformedByUserId,
            CreatedAt = DateTime.UtcNow
        };

        _context.PosCashMovements.Add(movement);
        await _context.SaveChangesAsync(cancellationToken);

        // جلب الحركة مع علاقاتها
        var savedMovement = await _context.PosCashMovements
            .Include(m => m.Session)
            .Include(m => m.PerformedByUser)
            .FirstOrDefaultAsync(m => m.Id == movement.Id, cancellationToken);

        return new PosCashMovementDto
        {
            Id = savedMovement!.Id,
            SessionId = savedMovement.SessionId,
            SessionNumber = savedMovement.Session.SessionNumber,
            Type = savedMovement.Type,
            Amount = savedMovement.Amount,
            Reason = savedMovement.Reason,
            Reference = savedMovement.Reference,
            Notes = savedMovement.Notes,
            MovementDate = savedMovement.MovementDate,
            PerformedByUserId = savedMovement.PerformedByUserId,
            PerformedByUserName = savedMovement.PerformedByUser?.FullNameAr ?? savedMovement.PerformedByUser?.Username ?? string.Empty
        };
    }
}

// ========================================================
// 2. أمر توريد وسحب النقدية الزائدة (Cash Drop)
// ========================================================
public class RecordCashDropCommand : IRequest<PosCashMovementDto>
{
    public int SessionId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "توريد النقدية الزائدة إلى الخزينة الرئيسية";
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public int PerformedByUserId { get; set; }
}

public class RecordCashDropCommandHandler : IRequestHandler<RecordCashDropCommand, PosCashMovementDto>
{
    private readonly IERPDbContext _context;
    private readonly IMediator _mediator;

    public RecordCashDropCommandHandler(IERPDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<PosCashMovementDto> Handle(RecordCashDropCommand request, CancellationToken cancellationToken)
    {
        // سحب الكاش الزائد هو حركة نقدية من نوع CashDrop
        var command = new RecordCashMovementCommand
        {
            SessionId = request.SessionId,
            Type = PosCashMovementType.CashDrop,
            Amount = request.Amount,
            Reason = request.Reason,
            Reference = request.Reference,
            Notes = request.Notes,
            PerformedByUserId = request.PerformedByUserId
        };

        return await _mediator.Send(command, cancellationToken);
    }
}

// ========================================================
// 3. أمر تحصيل ديون عميل للبيع الآجل (Debt Collection)
// ========================================================
public class CollectDebtCommand : IRequest<bool>
{
    public int SessionId { get; set; }
    public int CustomerId { get; set; }
    public int PaymentMethodId { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public int? PerformedByUserId { get; set; }
}

public class CollectDebtCommandHandler : IRequestHandler<CollectDebtCommand, bool>
{
    private readonly IERPDbContext _context;
    public CollectDebtCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(CollectDebtCommand request, CancellationToken cancellationToken)
    {
        var session = await _context.PosSessions
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.Open)
            throw new Exception("الوردية ليست مفتوحة لتحصيل ديون.");

        if (request.Amount <= 0)
            throw new Exception("قيمة التحصيل يجب أن تكون أكبر من الصفر.");

        // التحقق من وجود العميل
        var customer = await _context.Customers.FindAsync(new object[] { request.CustomerId }, cancellationToken)
            ?? throw new Exception("العميل غير موجود.");

        // جلب الفواتير الآجلة للعميل التي تحتوي على مبالغ متبقية مرتبة تصاعدياً حسب تاريخ الفاتورة (FIFO)
        var unpaidOrders = await _context.PosOrders
            .Where(o => o.CustomerId == request.CustomerId && o.RemainingAmount > 0 && o.Status == PosOrderStatus.Completed)
            .OrderBy(o => o.OrderDate)
            .ToListAsync(cancellationToken);

        var totalRemainingDebt = unpaidOrders.Sum(o => o.RemainingAmount);
        if (request.Amount > totalRemainingDebt && totalRemainingDebt > 0)
        {
            throw new Exception($"المبلغ المدخل ({request.Amount} د.ل) أكبر من إجمالي الدين المستحق على العميل ({totalRemainingDebt} د.ل).");
        }

        var remainingAmountToAllocate = request.Amount;

        foreach (var order in unpaidOrders)
        {
            if (remainingAmountToAllocate <= 0) break;

            var toPay = Math.Min(remainingAmountToAllocate, order.RemainingAmount);

            var payment = new PosPayment
            {
                OrderId = order.Id,
                PaymentMethodId = request.PaymentMethodId,
                Amount = toPay,
                Reference = request.Reference,
                Type = PosPaymentType.DebtCollection,
                Notes = request.Notes ?? $"تحصيل ذمة من الوردية {session.SessionNumber}",
                PaymentDate = DateTime.UtcNow,
                SessionId = request.SessionId,
                CreatedAt = DateTime.UtcNow
            };

            order.PaidAmount += toPay;
            order.RemainingAmount = Math.Max(0, order.RemainingAmount - toPay);

            _context.PosPayments.Add(payment);
            remainingAmountToAllocate -= toPay;
        }

        // إذا كان هناك فائض ولم توجد فواتير آجلة
        if (remainingAmountToAllocate > 0)
        {
            // نربطه بآخر فاتورة للعميل ونحدده كغير مخصص IsUnallocated
            var lastOrder = await _context.PosOrders
                .Where(o => o.CustomerId == request.CustomerId && o.Status == PosOrderStatus.Completed)
                .OrderByDescending(o => o.OrderDate)
                .FirstOrDefaultAsync(cancellationToken);

            if (lastOrder != null)
            {
                var payment = new PosPayment
                {
                    OrderId = lastOrder.Id,
                    PaymentMethodId = request.PaymentMethodId,
                    Amount = remainingAmountToAllocate,
                    Reference = request.Reference,
                    Type = PosPaymentType.DebtCollection,
                    Notes = request.Notes ?? "دفعة مقدمة غير مخصصة (تحصيل فائض دين)",
                    PaymentDate = DateTime.UtcNow,
                    SessionId = request.SessionId,
                    CreatedAt = DateTime.UtcNow,
                    IsUnallocated = true
                };
                _context.PosPayments.Add(payment);
            }
            else
            {
                throw new Exception("لا توجد أي فواتير سابقة لهذا العميل لتخصيص التحصيل عليها.");
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
