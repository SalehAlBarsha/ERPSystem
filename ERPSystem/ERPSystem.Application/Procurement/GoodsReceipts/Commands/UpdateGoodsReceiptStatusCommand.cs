using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Application.Inventory.Movements.Commands;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Procurement.GoodsReceipts.Commands;

public class UpdateGoodsReceiptStatusResult
{
    public bool Success { get; set; }
    public bool AutoApproved { get; set; }
    public int? InventoryMovementId { get; set; }
}

public class UpdateGoodsReceiptStatusCommand : IRequest<UpdateGoodsReceiptStatusResult>
{
    public int Id { get; set; }
    public GoodsReceiptStatus NewStatus { get; set; }
}

public class UpdateGoodsReceiptStatusCommandHandler : IRequestHandler<UpdateGoodsReceiptStatusCommand, UpdateGoodsReceiptStatusResult>
{
    private readonly IERPDbContext _context;
    private readonly IMediator _mediator;
    public UpdateGoodsReceiptStatusCommandHandler(IERPDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<UpdateGoodsReceiptStatusResult> Handle(UpdateGoodsReceiptStatusCommand request, CancellationToken cancellationToken)
    {
        var gr = await _context.GoodsReceipts
            .Include(g => g.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("محضر الاستلام غير موجود.");

        var resultObj = new UpdateGoodsReceiptStatusResult { Success = true };
        
        if (request.NewStatus == GoodsReceiptStatus.Confirmed && gr.Status == GoodsReceiptStatus.Draft)
        {
            if (gr.PurchaseOrderId.HasValue)
            {
                var po = await _context.PurchaseOrders
                    .Include(p => p.Lines)
                    .FirstOrDefaultAsync(p => p.Id == gr.PurchaseOrderId, cancellationToken);
                
                if (po != null)
                {
                    foreach(var line in gr.Lines)
                    {
                        var poLine = po.Lines.FirstOrDefault(l => l.ItemId == line.ItemId);
                        if(poLine != null)
                        {
                            poLine.ReceivedQuantity += line.ReceivedQuantity;
                        }
                    }
                }
            }

            // Generate movement number
            var lastMovement = await _context.InventoryMovements
                .Where(m => m.MovementNumber.StartsWith($"GR-{DateTime.Now:yyyyMMdd}-"))
                .OrderByDescending(m => m.MovementNumber)
                .FirstOrDefaultAsync(cancellationToken);

            int nextSeq = 1;
            if (lastMovement != null)
            {
                var parts = lastMovement.MovementNumber.Split('-');
                var seqStr = parts[^1];
                if (int.TryParse(seqStr, out var lastSeq))
                {
                    nextSeq = lastSeq + 1;
                }
            }
            string movementNum = $"GR-{DateTime.Now:yyyyMMdd}-{nextSeq:D4}";

            // Load PO lines to get purchase prices
            Dictionary<int, decimal> poItemPrices = new();
            if (gr.PurchaseOrderId.HasValue)
            {
                poItemPrices = await _context.PurchaseOrderLines
                    .Where(pol => pol.PurchaseOrderId == gr.PurchaseOrderId.Value)
                    .ToDictionaryAsync(pol => pol.ItemId, pol => pol.UnitPrice, cancellationToken);
            }

            // Check if any items are batch or serial-tracked
            var itemIds = gr.Lines.Select(l => l.ItemId).ToList();
            var items = await _context.Items
                .Where(i => itemIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, cancellationToken);

            var hasTrackedItems = gr.Lines.Any(l => items.TryGetValue(l.ItemId, out var item) && (item.IsBatchTracked || item.IsSerialTracked));

            var lineOrder = 1;
            var movementLines = new List<InventoryMovementLine>();
            foreach (var l in gr.Lines)
            {
                if (!poItemPrices.TryGetValue(l.ItemId, out decimal unitCost))
                {
                    var item = items.TryGetValue(l.ItemId, out var i) ? i : await _context.Items.FindAsync(new object[] { l.ItemId }, cancellationToken);
                    unitCost = item?.LastPurchaseCost > 0 ? item.LastPurchaseCost : (item?.CurrentCost ?? 0);
                }

                movementLines.Add(new InventoryMovementLine
                {
                    ItemId = l.ItemId,
                    Quantity = l.ReceivedQuantity,
                    UnitCost = unitCost,
                    TotalCost = l.ReceivedQuantity * unitCost,
                    LineOrder = lineOrder++,
                    Notes = l.Notes
                });
            }

            var movement = new InventoryMovement
            {
                MovementNumber = movementNum,
                MovementType = MovementType.GoodsReceipt,
                Status = MovementStatus.Draft,
                MovementDate = gr.ReceiptDate,
                WarehouseId = gr.WarehouseId,
                PurchaseOrderId = gr.PurchaseOrderId,
                VendorId = gr.VendorId,
                Description = $"حركة استلام مخزني تلقائية لمحضر الاستلام رقم {gr.ReceiptNumber}",
                Reference = gr.ReceiptNumber,
                CreatedAt = DateTime.UtcNow,
                Lines = movementLines
            };

            _context.InventoryMovements.Add(movement);
            await _context.SaveChangesAsync(cancellationToken);
            resultObj.InventoryMovementId = movement.Id;

            if (!hasTrackedItems)
            {
                // Approve the movement. This will update the stock levels, WAC, and create the journal entry!
                var approveCommand = new ApproveInventoryMovementCommand 
                { 
                    Id = movement.Id, 
                    PostJournalEntry = true 
                };
                await _mediator.Send(approveCommand, cancellationToken);
                resultObj.AutoApproved = true;
            }
            else
            {
                resultObj.AutoApproved = false;
            }
        }

        gr.Status = request.NewStatus;
        await _context.SaveChangesAsync(cancellationToken);
        return resultObj;
    }
}
