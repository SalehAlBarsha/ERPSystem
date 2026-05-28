using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.GoodsReceipts.Commands;

public class CreateGoodsReceiptCommand : IRequest<int>
{
    public DateTime ReceiptDate { get; set; }
    public int VendorId { get; set; }
    public int WarehouseId { get; set; }
    public int? PurchaseOrderId { get; set; }
    public string? ReceivedBy { get; set; }
    public string? Notes { get; set; }

    public List<CreateGoodsReceiptLineCommand> Lines { get; set; } = new();
}

public class CreateGoodsReceiptLineCommand
{
    public int ItemId { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public string? Notes { get; set; }
}

public class CreateGoodsReceiptCommandHandler : IRequestHandler<CreateGoodsReceiptCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateGoodsReceiptCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateGoodsReceiptCommand request, CancellationToken cancellationToken)
    {
        var settings = await _context.ProcurementSettings.FirstOrDefaultAsync(cancellationToken);
        string prefix = settings?.GoodsReceiptPrefix ?? "GR-";
        
        var count = await _context.GoodsReceipts.CountAsync(cancellationToken);
        string newNumber = $"{prefix}{DateTime.Now:yyyyMMdd}-{(count + 1):D4}";

        var gr = new GoodsReceipt
        {
            ReceiptNumber = newNumber,
            ReceiptDate = request.ReceiptDate,
            VendorId = request.VendorId,
            WarehouseId = request.WarehouseId,
            PurchaseOrderId = request.PurchaseOrderId,
            ReceivedBy = request.ReceivedBy,
            Status = GoodsReceiptStatus.Draft,
            Notes = request.Notes,
            Lines = request.Lines.Select(l => new GoodsReceiptLine
            {
                ItemId = l.ItemId,
                ReceivedQuantity = l.ReceivedQuantity,
                Notes = l.Notes
            }).ToList()
        };

        _context.GoodsReceipts.Add(gr);
        
        // If linked to PO, we might want to update the ReceivedQuantity in PO Lines. (Deferred to approval)

        await _context.SaveChangesAsync(cancellationToken);

        return gr.Id;
    }
}
