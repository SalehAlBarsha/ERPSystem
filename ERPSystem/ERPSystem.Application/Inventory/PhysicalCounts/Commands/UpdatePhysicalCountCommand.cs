using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.PhysicalCounts.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.PhysicalCounts.Commands;

public class UpdatePhysicalCountCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public List<PhysicalCountLineInput> Lines { get; set; } = new List<PhysicalCountLineInput>();
}

public class UpdatePhysicalCountCommandHandler : IRequestHandler<UpdatePhysicalCountCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdatePhysicalCountCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdatePhysicalCountCommand request, CancellationToken cancellationToken)
    {
        var count = await _context.PhysicalCounts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (count == null)
            throw new Exception("جلسة الجرد الفعلي غير موجودة.");

        if (count.Status == PhysicalCountStatus.Approved || count.Status == PhysicalCountStatus.Cancelled)
            throw new Exception("لا يمكن تعديل جلسة جرد معتمدة أو ملغاة.");

        count.Description = request.Description;
        count.Notes = request.Notes;
        count.Status = PhysicalCountStatus.InProgress;
        count.UpdatedBy = "System";
        count.UpdatedAt = DateTime.Now;

        // Update line quantities
        foreach (var line in count.Lines)
        {
            var input = request.Lines.FirstOrDefault(l => l.ItemId == line.ItemId && l.ItemBatchId == line.ItemBatchId)
                     ?? (line.ItemBatchId == null ? request.Lines.FirstOrDefault(l => l.ItemId == line.ItemId) : null);

            if (input != null)
            {
                line.CountedQuantity = input.CountedQuantity;
                if (input.UnitCost.HasValue && input.UnitCost.Value >= 0)
                {
                    line.UnitCost = input.UnitCost.Value;
                }
                line.Notes = input.Notes;
                if (input.ItemBatchId.HasValue)
                {
                    line.ItemBatchId = input.ItemBatchId;
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
