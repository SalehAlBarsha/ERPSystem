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
    public int? ReceivedByEmployeeId { get; set; }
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
        if (request.Lines == null || !request.Lines.Any())
            throw new Exception("يجب إضافة بند واحد على الأقل في محضر الاستلام.");

        foreach (var l in request.Lines)
        {
            if (l.ItemId <= 0)
                throw new Exception("يرجى اختيار الصنف لجميع البنود المضافة.");

            var item = await _context.Items.FindAsync(new object[] { l.ItemId }, cancellationToken)
                ?? throw new Exception($"الصنف ذو الرقم {l.ItemId} غير موجود.");

            if (l.ReceivedQuantity <= 0)
                throw new Exception($"الكمية المستلمة يجب أن تكون أكبر من الصفر للصنف {item.NameAr}.");
        }

        var settings = await _context.ProcurementSettings.FirstOrDefaultAsync(cancellationToken);
        string prefix = settings?.GoodsReceiptPrefix ?? "GR-";
        
        var todayStr = DateTime.Now.ToString("yyyyMMdd");
        var lastReceipt = await _context.GoodsReceipts
            .Where(r => r.ReceiptNumber.StartsWith($"{prefix}{todayStr}-"))
            .OrderByDescending(r => r.ReceiptNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextSeq = 1;
        if (lastReceipt != null)
        {
            var parts = lastReceipt.ReceiptNumber.Split('-');
            var seqStr = parts[^1];
            if (int.TryParse(seqStr, out var lastSeq))
            {
                nextSeq = lastSeq + 1;
            }
        }
        string newNumber = $"{prefix}{todayStr}-{nextSeq:D4}";

        var gr = new GoodsReceipt
        {
            ReceiptNumber = newNumber,
            ReceiptDate = request.ReceiptDate,
            VendorId = request.VendorId,
            WarehouseId = request.WarehouseId,
            PurchaseOrderId = request.PurchaseOrderId,
            ReceivedByEmployeeId = request.ReceivedByEmployeeId,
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
