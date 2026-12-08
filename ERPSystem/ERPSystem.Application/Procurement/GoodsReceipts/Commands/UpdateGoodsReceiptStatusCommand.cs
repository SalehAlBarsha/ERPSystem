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

        var useTx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory" && _context.Database.CurrentTransaction == null;
        await using var tx = useTx ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;

        var resultObj = new UpdateGoodsReceiptStatusResult { Success = true };
        
        if (request.NewStatus == GoodsReceiptStatus.Confirmed && gr.Status == GoodsReceiptStatus.Draft)
        {
            // Enforce Technical Inspection (Receipt Inspection) check
            var inspection = await _context.ReceiptInspections
                .Include(ri => ri.Lines)
                .FirstOrDefaultAsync(ri => ri.GoodsReceiptId == gr.Id, cancellationToken);

            if (inspection == null)
                throw new Exception("يجب إجراء الفحص الفني لمحضر الاستلام أولاً قبل تأكيده.");

            if (inspection.Status == ReceiptInspectionStatus.Pending)
                throw new Exception("لا يمكن تأكيد محضر الاستلام لأن الفحص الفني لا يزال معلقاً.");

            if (inspection.Status == ReceiptInspectionStatus.Rejected)
                throw new Exception("لا يمكن تأكيد محضر الاستلام لأن الفحص الفني مرفوض.");

            if (inspection.Status == ReceiptInspectionStatus.PartiallyAccepted || inspection.Status == ReceiptInspectionStatus.FullyAccepted)
            {
                // Adjust Goods Receipt lines to match accepted quantities from inspection
                foreach (var line in gr.Lines)
                {
                    var inspectionLine = inspection.Lines.FirstOrDefault(il => il.ItemId == line.ItemId);
                    if (inspectionLine != null)
                    {
                        line.ReceivedQuantity = inspectionLine.AcceptedQuantity;
                    }
                }
            }

            // Update Purchase Order received quantities and status immediately upon confirmation
            if (gr.PurchaseOrderId.HasValue)
            {
                var po = await _context.PurchaseOrders
                    .Include(p => p.Lines)
                    .FirstOrDefaultAsync(p => p.Id == gr.PurchaseOrderId.Value, cancellationToken);
                if (po != null)
                {
                    foreach (var line in gr.Lines)
                    {
                        var poLine = po.Lines.FirstOrDefault(l => l.ItemId == line.ItemId);
                        if (poLine != null)
                        {
                            poLine.ReceivedQuantity += line.ReceivedQuantity;
                        }
                    }

                    // Recalculate PO Status based on received quantities
                    if (po.Lines.All(l => l.ReceivedQuantity >= l.Quantity))
                    {
                        po.Status = PurchaseOrderStatus.FullyReceived;
                    }
                    else if (po.Lines.Any(l => l.ReceivedQuantity > 0))
                    {
                        po.Status = PurchaseOrderStatus.PartiallyReceived;
                    }
                    else
                    {
                        po.Status = PurchaseOrderStatus.Approved;
                    }
                }
            }

            // Generate movement number
            var todayStr = DateTime.Now.ToString("yyyyMMdd");
            var lastMovement = await _context.InventoryMovements
                .Where(m => m.MovementNumber.StartsWith($"GR-{todayStr}-"))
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
                var poLines = await _context.PurchaseOrderLines
                    .Where(pol => pol.PurchaseOrderId == gr.PurchaseOrderId.Value)
                    .ToListAsync(cancellationToken);
                foreach (var pol in poLines)
                {
                    poItemPrices[pol.ItemId] = pol.UnitPrice;
                }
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
                if (l.ReceivedQuantity <= 0) continue; // Skip items with 0 accepted quantities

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

            if (!movementLines.Any())
                throw new Exception("لا توجد بنود مقبولة للاستلام في هذا المحضر بعد تطبيق نتائج الفحص الفني.");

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
        if (tx != null) await tx.CommitAsync(cancellationToken);
        return resultObj;
    }
}
