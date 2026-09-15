using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Movements.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Movements.Commands;

public class CreateCombinedAdjustmentCommand : IRequest<CombinedAdjustmentResultDto>
{
    public DateTime MovementDate { get; set; } = DateTime.Today;
    public int WarehouseId { get; set; }
    public string? Reference { get; set; }
    public string? Description { get; set; }
    public int? CostCenterId { get; set; }
    public IssueReason? IssueReason { get; set; } = Domain.Inventory.Enums.IssueReason.ShortageAdjustment;
    public AdditionReason? AdditionReason { get; set; } = Domain.Inventory.Enums.AdditionReason.OverageAdjustment;
    public bool PostImmediately { get; set; }
    public List<InventoryMovementLineInput> Lines { get; set; } = new();
}

public class CombinedAdjustmentResultDto
{
    public int? ShortageMovementId { get; set; }
    public string? ShortageMovementNumber { get; set; }
    public int? OverageMovementId { get; set; }
    public string? OverageMovementNumber { get; set; }
    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }
    public int TotalLinesCount { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class CreateCombinedAdjustmentCommandHandler : IRequestHandler<CreateCombinedAdjustmentCommand, CombinedAdjustmentResultDto>
{
    private readonly IERPDbContext _context;
    private readonly IMediator _mediator;

    public CreateCombinedAdjustmentCommandHandler(IERPDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<CombinedAdjustmentResultDto> Handle(CreateCombinedAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var validLines = request.Lines.Where(l => l.ItemId > 0 && l.Quantity > 0).ToList();
        if (!validLines.Any())
            throw new Exception("يجب إضافة سطر واحد على الأقل بصنف وكمية صحيحة.");

        var shortageLines = validLines.Where(l => l.IsShortage).ToList();
        var overageLines = validLines.Where(l => !l.IsShortage).ToList();

        var result = new CombinedAdjustmentResultDto
        {
            TotalLinesCount = validLines.Count
        };

        var refCode = !string.IsNullOrWhiteSpace(request.Reference)
            ? request.Reference
            : $"ADJ-MIXED-{DateTime.Now:yyyyMMdd-HHmmss}";

        InventoryMovement? shortageMov = null;
        InventoryMovement? overageMov = null;

        // 1. Create Shortage Movement if any shortage lines exist
        if (shortageLines.Any())
        {
            var shortageCmd = new CreateInventoryMovementCommand
            {
                MovementType = MovementType.ShortageAdjustment,
                MovementDate = request.MovementDate,
                WarehouseId = request.WarehouseId,
                Reference = refCode,
                Description = string.IsNullOrWhiteSpace(request.Description)
                    ? "تسوية عجز جردي (تسوية مختلطة)"
                    : $"{request.Description} (عجز)",
                IssueReason = request.IssueReason ?? IssueReason.ShortageAdjustment,
                CostCenterId = request.CostCenterId,
                Lines = shortageLines
            };

            var shortageId = await _mediator.Send(shortageCmd, cancellationToken);
            result.ShortageMovementId = shortageId;

            // Update balances without posting journal entry yet (post compound JE later)
            if (request.PostImmediately)
            {
                await _mediator.Send(new ApproveInventoryMovementCommand { Id = shortageId, PostJournalEntry = false }, cancellationToken);
            }

            shortageMov = await _context.InventoryMovements
                .Include(m => m.Lines)
                .Include(m => m.Warehouse)
                .FirstOrDefaultAsync(m => m.Id == shortageId, cancellationToken);

            result.ShortageMovementNumber = shortageMov?.MovementNumber;
        }

        // 2. Create Overage Movement if any overage lines exist
        if (overageLines.Any())
        {
            var overageCmd = new CreateInventoryMovementCommand
            {
                MovementType = MovementType.OverageAdjustment,
                MovementDate = request.MovementDate,
                WarehouseId = request.WarehouseId,
                Reference = refCode,
                Description = string.IsNullOrWhiteSpace(request.Description)
                    ? "تسوية فائض جردي (تسوية مختلطة)"
                    : $"{request.Description} (فائض)",
                AdditionReason = request.AdditionReason ?? AdditionReason.OverageAdjustment,
                CostCenterId = request.CostCenterId,
                Lines = overageLines
            };

            var overageId = await _mediator.Send(overageCmd, cancellationToken);
            result.OverageMovementId = overageId;

            // Update balances without posting journal entry yet (post compound JE later)
            if (request.PostImmediately)
            {
                await _mediator.Send(new ApproveInventoryMovementCommand { Id = overageId, PostJournalEntry = false }, cancellationToken);
            }

            overageMov = await _context.InventoryMovements
                .Include(m => m.Lines)
                .Include(m => m.Warehouse)
                .FirstOrDefaultAsync(m => m.Id == overageId, cancellationToken);

            result.OverageMovementNumber = overageMov?.MovementNumber;
        }

        // 3. If PostImmediately is requested: create the COMPOUND journal entry!
        if (request.PostImmediately)
        {
            var compoundJe = await InventoryJournalEntryHelper.CreateCompoundAdjustmentJournalEntry(
                _context,
                shortageMov,
                overageMov,
                cancellationToken);

            if (shortageMov != null)
            {
                shortageMov.Status = MovementStatus.Posted;
            }
            if (overageMov != null)
            {
                overageMov.Status = MovementStatus.Posted;
            }

            await _context.SaveChangesAsync(cancellationToken);

            result.JournalEntryId = compoundJe.Id;
            result.JournalEntryNumber = compoundJe.EntryNumber;
            result.Message = $"تم حفظ وترحيل التسوية المختلطة بنجاح بالقيد المركب {compoundJe.EntryNumber}.";
        }
        else
        {
            result.Message = "تم حفظ مسودات التسوية المختلطة بنجاح.";
        }

        return result;
    }
}
