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

        if (diffLines.Any())
        {
            // Group into ShortageAdjustment lines (diff < 0) and OverageAdjustment lines (diff > 0)
            var shortages = diffLines.Where(l => l.DifferenceQuantity < 0).ToList();
            var overages = diffLines.Where(l => l.DifferenceQuantity > 0).ToList();

            if (shortages.Any())
            {
                var createCmd = new CreateInventoryMovementCommand
                {
                    MovementType = MovementType.ShortageAdjustment,
                    MovementDate = DateTime.Now,
                    WarehouseId = count.WarehouseId,
                    Description = $"تسوية عجز جرد فعلي رقم {count.CountNumber}",
                    IssueReason = IssueReason.ShortageAdjustment,
                    Lines = shortages.Select(l => new InventoryMovementLineInput
                    {
                        ItemId = l.ItemId,
                        Quantity = Math.Abs(l.DifferenceQuantity),
                        UnitCost = l.UnitCost,
                        BatchNumber = l.ItemBatch?.BatchNumber,
                        Notes = $"عجز جرد - النظام: {l.SystemQuantity}، الفعلي: {l.CountedQuantity}"
                    }).ToList()
                };

                var movementId = await _mediator.Send(createCmd, cancellationToken);
                await _mediator.Send(new ApproveInventoryMovementCommand { Id = movementId }, cancellationToken);
                count.AdjustmentMovementId = movementId;
            }

            if (overages.Any())
            {
                var createCmd = new CreateInventoryMovementCommand
                {
                    MovementType = MovementType.OverageAdjustment,
                    MovementDate = DateTime.Now,
                    WarehouseId = count.WarehouseId,
                    Description = $"تسوية زيادة جرد فعلي رقم {count.CountNumber}",
                    AdditionReason = AdditionReason.OverageAdjustment,
                    Lines = overages.Select(l => new InventoryMovementLineInput
                    {
                        ItemId = l.ItemId,
                        Quantity = l.DifferenceQuantity,
                        UnitCost = l.UnitCost,
                        BatchNumber = l.ItemBatch?.BatchNumber,
                        Notes = $"زيادة جرد - النظام: {l.SystemQuantity}، الفعلي: {l.CountedQuantity}"
                    }).ToList()
                };

                var movementId = await _mediator.Send(createCmd, cancellationToken);
                await _mediator.Send(new ApproveInventoryMovementCommand { Id = movementId }, cancellationToken);
                if (!count.AdjustmentMovementId.HasValue)
                {
                    count.AdjustmentMovementId = movementId;
                }
            }
        }

        count.Status = PhysicalCountStatus.Approved;
        count.ApprovedAt = DateTime.Now;
        count.ApprovedBy = "System";
        count.UpdatedAt = DateTime.Now;
        count.UpdatedBy = "System";

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
