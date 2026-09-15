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
    public int MovementId { get; set; }
    public string? MovementNumber { get; set; }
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

        var refCode = !string.IsNullOrWhiteSpace(request.Reference)
            ? request.Reference
            : $"ADJ-MIXED-{DateTime.Now:yyyyMMdd-HHmmss}";

        var createCmd = new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockAdjustment,
            MovementDate = request.MovementDate,
            WarehouseId = request.WarehouseId,
            Reference = refCode,
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? "تسوية جردية (عجز وفائض)"
                : request.Description,
            IssueReason = request.IssueReason ?? IssueReason.ShortageAdjustment,
            AdditionReason = request.AdditionReason ?? AdditionReason.OverageAdjustment,
            CostCenterId = request.CostCenterId,
            Lines = validLines
        };

        var movementId = await _mediator.Send(createCmd, cancellationToken);

        if (request.PostImmediately)
        {
            await _mediator.Send(new ApproveInventoryMovementCommand { Id = movementId, PostJournalEntry = true }, cancellationToken);
        }

        var mov = await _context.InventoryMovements
            .Include(m => m.JournalEntry)
            .FirstOrDefaultAsync(m => m.Id == movementId, cancellationToken);

        var result = new CombinedAdjustmentResultDto
        {
            MovementId = movementId,
            MovementNumber = mov?.MovementNumber,
            ShortageMovementId = movementId,
            ShortageMovementNumber = mov?.MovementNumber,
            JournalEntryId = mov?.JournalEntryId,
            JournalEntryNumber = mov?.JournalEntry?.EntryNumber,
            TotalLinesCount = validLines.Count,
            Message = request.PostImmediately && mov?.JournalEntry != null
                ? $"تم حفظ وترحيل إذن التسوية الجردية رقم {mov.MovementNumber} بنجاح بالقيد المركب {mov.JournalEntry.EntryNumber}."
                : $"تم حفظ إذن التسوية الجردية رقم {mov?.MovementNumber} كمسودة بنجاح."
        };

        return result;
    }
}
