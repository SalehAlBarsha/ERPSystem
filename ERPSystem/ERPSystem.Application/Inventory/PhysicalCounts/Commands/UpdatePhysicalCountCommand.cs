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
    public string? UpdatedBy { get; set; }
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
        count.UpdatedBy = string.IsNullOrWhiteSpace(request.UpdatedBy) ? "System" : request.UpdatedBy;
        count.UpdatedAt = DateTime.Now;

        // Update existing line quantities and allow adding newly discovered lines
        foreach (var input in request.Lines)
        {
            if (input.CountedQuantity < 0)
                throw new Exception("الكمية المجرودة لا يمكن أن تكون سالبة.");

            var existingLine = count.Lines.FirstOrDefault(l => l.ItemId == input.ItemId && l.ItemBatchId == input.ItemBatchId)
                             ?? (input.ItemBatchId == null ? count.Lines.FirstOrDefault(l => l.ItemId == input.ItemId) : null);

            if (existingLine != null)
            {
                existingLine.CountedQuantity = input.CountedQuantity;
                if (input.UnitCost.HasValue && input.UnitCost.Value >= 0)
                {
                    existingLine.UnitCost = input.UnitCost.Value;
                }
                existingLine.Notes = input.Notes;
                if (input.ItemBatchId.HasValue)
                {
                    existingLine.ItemBatchId = input.ItemBatchId;
                }
            }
            else if (input.ItemId > 0)
            {
                var item = await _context.Items.FindAsync(new object[] { input.ItemId }, cancellationToken);
                if (item == null || !item.TrackInventory) continue;

                decimal sysQty = 0m;
                if (input.ItemBatchId.HasValue)
                {
                    var bb = await _context.ItemBatchBalances
                        .AsNoTracking()
                        .FirstOrDefaultAsync(b => b.ItemBatchId == input.ItemBatchId.Value && b.WarehouseId == count.WarehouseId, cancellationToken);
                    sysQty = bb?.Quantity ?? 0m;
                }
                else
                {
                    var wb = await _context.ItemWarehouseBalances
                        .AsNoTracking()
                        .FirstOrDefaultAsync(b => b.ItemId == input.ItemId && b.WarehouseId == count.WarehouseId, cancellationToken);
                    sysQty = wb?.Quantity ?? 0m;
                }

                var balCost = await _context.ItemWarehouseBalances
                    .AsNoTracking()
                    .Where(b => b.ItemId == input.ItemId && b.WarehouseId == count.WarehouseId)
                    .Select(b => b.AverageCost)
                    .FirstOrDefaultAsync(cancellationToken);

                count.Lines.Add(new PhysicalCountLine
                {
                    ItemId = input.ItemId,
                    ItemBatchId = input.ItemBatchId,
                    SystemQuantity = sysQty,
                    CountedQuantity = input.CountedQuantity,
                    UnitCost = input.UnitCost.HasValue && input.UnitCost.Value >= 0 ? input.UnitCost.Value : (balCost > 0 ? balCost : item.CurrentCost),
                    Notes = input.Notes
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
