using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Application.Inventory.Movements.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.PhysicalCounts.Commands;

public class ApprovePhysicalCountCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string? ApprovedBy { get; set; }
}

public class ApprovePhysicalCountCommandHandler : IRequestHandler<ApprovePhysicalCountCommand, bool>
{
    private readonly IERPDbContext _context;
    private readonly IMediator _mediator;

    public ApprovePhysicalCountCommandHandler(IERPDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<bool> Handle(ApprovePhysicalCountCommand request, CancellationToken cancellationToken)
    {
        var count = await _context.PhysicalCounts
            .Include(c => c.Lines).ThenInclude(l => l.Item)
            .Include(c => c.Lines).ThenInclude(l => l.ItemBatch)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (count == null)
            throw new Exception("جلسة الجرد الفعلي غير موجودة.");

        if (count.Status == PhysicalCountStatus.Approved)
            throw new Exception("جلسة الجرد معتمدة بالفعل.");

        if (count.Status == PhysicalCountStatus.Cancelled)
            throw new Exception("لا يمكن اعتماد جلسة جرد ملغاة.");

        var diffLines = count.Lines.Where(l => l.DifferenceQuantity != 0).ToList();

        var serialVarianceItems = diffLines.Where(l => l.Item.IsSerialTracked).Select(l => l.Item.NameAr).Distinct().ToList();
        if (serialVarianceItems.Any())
        {
            throw new Exception($"لا يمكن اعتماد فروقات الجرد تلقائياً لأصناف متتبعة بالأرقام التسلسلية ({string.Join("، ", serialVarianceItems)}). يرجى تسويتها عبر شاشة التسويات الجردية وتحديد الأرقام التسلسلية.");
        }

        var approver = string.IsNullOrWhiteSpace(request.ApprovedBy) ? "System" : request.ApprovedBy;

        if (diffLines.Any())
        {
            var shortages = diffLines.Where(l => l.DifferenceQuantity < 0).ToList();
            var overages = diffLines.Where(l => l.DifferenceQuantity > 0).ToList();

            MovementType movType;
            if (shortages.Any() && overages.Any())
                movType = MovementType.StockAdjustment;
            else if (shortages.Any())
                movType = MovementType.ShortageAdjustment;
            else
                movType = MovementType.OverageAdjustment;

            var createCmd = new CreateInventoryMovementCommand
            {
                MovementType = movType,
                MovementDate = DateTime.Now,
                WarehouseId = count.WarehouseId,
                Description = $"تسوية جرد فعلي رقم {count.CountNumber}",
                IssueReason = IssueReason.ShortageAdjustment,
                AdditionReason = AdditionReason.OverageAdjustment,
                Lines = diffLines.Select(l => new InventoryMovementLineInput
                {
                    ItemId = l.ItemId,
                    Quantity = Math.Abs(l.DifferenceQuantity),
                    UnitCost = l.UnitCost,
                    BatchNumber = l.ItemBatch?.BatchNumber,
                    IsShortage = l.DifferenceQuantity < 0,
                    Notes = $"فارق جرد - النظام: {l.SystemQuantity}، الفعلي: {l.CountedQuantity}"
                }).ToList()
            };

            var movementId = await _mediator.Send(createCmd, cancellationToken);
            await _mediator.Send(new ApproveInventoryMovementCommand { Id = movementId, PostJournalEntry = true, ApprovedBy = approver }, cancellationToken);
            count.AdjustmentMovementId = movementId;
        }

        count.Status = PhysicalCountStatus.Approved;
        count.ApprovedAt = DateTime.Now;
        count.ApprovedBy = approver;
        count.UpdatedAt = DateTime.Now;
        count.UpdatedBy = approver;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
