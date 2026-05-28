using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.GoodsReceipts.Commands;

public class UpdateGoodsReceiptStatusCommand : IRequest<bool>
{
    public int Id { get; set; }
    public GoodsReceiptStatus NewStatus { get; set; }
}

public class UpdateGoodsReceiptStatusCommandHandler : IRequestHandler<UpdateGoodsReceiptStatusCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateGoodsReceiptStatusCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateGoodsReceiptStatusCommand request, CancellationToken cancellationToken)
    {
        var gr = await _context.GoodsReceipts
            .Include(g => g.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("محضر الاستلام غير موجود.");
        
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
        }

        gr.Status = request.NewStatus;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
