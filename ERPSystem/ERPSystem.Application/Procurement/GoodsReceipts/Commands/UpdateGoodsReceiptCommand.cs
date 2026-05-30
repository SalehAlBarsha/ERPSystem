using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.GoodsReceipts.Commands;

public class UpdateGoodsReceiptCommand : IRequest<bool>
{
    public int Id { get; set; }
    public DateTime ReceiptDate { get; set; }
    public int VendorId { get; set; }
    public int WarehouseId { get; set; }
    public int? PurchaseOrderId { get; set; }
    public int? ReceivedByEmployeeId { get; set; }
    public string? Notes { get; set; }

    public List<UpdateGoodsReceiptLineCommand> Lines { get; set; } = new();
}

public class UpdateGoodsReceiptLineCommand
{
    public int ItemId { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public string? Notes { get; set; }
}

public class UpdateGoodsReceiptCommandHandler : IRequestHandler<UpdateGoodsReceiptCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateGoodsReceiptCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateGoodsReceiptCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines == null || !request.Lines.Any())
            throw new Exception("يجب إضافة بند واحد على الأقل في محضر الاستلام.");

        foreach (var l in request.Lines)
        {
            var item = await _context.Items.FindAsync(new object[] { l.ItemId }, cancellationToken)
                ?? throw new Exception($"الصنف ذو الرقم {l.ItemId} غير موجود.");

            if (l.ReceivedQuantity <= 0)
                throw new Exception($"الكمية المستلمة يجب أن تكون أكبر من الصفر للصنف {item.NameAr}.");
        }

        var gr = await _context.GoodsReceipts
            .Include(g => g.Lines)
            .FirstOrDefaultAsync(g => g.Id == request.Id, cancellationToken)
            ?? throw new Exception("محضر الاستلام غير موجود.");

        if (gr.Status != GoodsReceiptStatus.Draft)
            throw new Exception("لا يمكن تعديل محضر الاستلام إلا إذا كان في حالة مسودة.");

        gr.ReceiptDate = request.ReceiptDate;
        gr.VendorId = request.VendorId;
        gr.WarehouseId = request.WarehouseId;
        gr.PurchaseOrderId = request.PurchaseOrderId;
        gr.ReceivedByEmployeeId = request.ReceivedByEmployeeId;
        gr.Notes = request.Notes;
        gr.UpdatedAt = DateTime.UtcNow;

        _context.GoodsReceiptLines.RemoveRange(gr.Lines);

        gr.Lines = request.Lines.Select(l => new GoodsReceiptLine
        {
            ItemId = l.ItemId,
            ReceivedQuantity = l.ReceivedQuantity,
            Notes = l.Notes
        }).ToList();

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
