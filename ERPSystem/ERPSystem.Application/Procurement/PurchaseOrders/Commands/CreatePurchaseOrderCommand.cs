using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.PurchaseOrders.Commands;

public class CreatePurchaseOrderCommand : IRequest<int>
{
    public DateTime OrderDate { get; set; }
    public DateTime ExpectedDeliveryDate { get; set; }
    public int VendorId { get; set; }
    public int? PurchaseRequestId { get; set; }
    public int? SupplierQuotationId { get; set; }
    public decimal TaxAmount { get; set; }
    public string? PaymentTerms { get; set; }
    public string? Notes { get; set; }

    public List<CreatePurchaseOrderLineCommand> Lines { get; set; } = new();
}

public class CreatePurchaseOrderLineCommand
{
    public int ItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class CreatePurchaseOrderCommandHandler : IRequestHandler<CreatePurchaseOrderCommand, int>
{
    private readonly IERPDbContext _context;
    public CreatePurchaseOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreatePurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines == null || !request.Lines.Any())
            throw new Exception("يجب إضافة بند واحد على الأقل في أمر الشراء.");

        foreach (var l in request.Lines)
        {
            var item = await _context.Items.FindAsync(new object[] { l.ItemId }, cancellationToken)
                ?? throw new Exception($"الصنف ذو الرقم {l.ItemId} غير موجود.");

            if (l.Quantity <= 0)
                throw new Exception($"الكمية يجب أن تكون أكبر من الصفر للصنف {item.NameAr}.");
            if (l.UnitPrice < 0)
                throw new Exception($"سعر الوحدة لا يمكن أن يكون سالباً للصنف {item.NameAr}.");
        }

        var settings = await _context.ProcurementSettings.FirstOrDefaultAsync(cancellationToken);
        string prefix = settings?.PurchaseOrderPrefix ?? "PO-";
        
        var count = await _context.PurchaseOrders.CountAsync(cancellationToken);
        string newNumber = $"{prefix}{DateTime.Now:yyyyMMdd}-{(count + 1):D4}";

        var po = new PurchaseOrder
        {
            OrderNumber = newNumber,
            OrderDate = request.OrderDate,
            ExpectedDeliveryDate = request.ExpectedDeliveryDate,
            VendorId = request.VendorId,
            PurchaseRequestId = request.PurchaseRequestId,
            SupplierQuotationId = request.SupplierQuotationId,
            TaxAmount = request.TaxAmount,
            PaymentTerms = request.PaymentTerms ?? settings?.DefaultPurchaseOrderTerms,
            Notes = request.Notes,
            Status = PurchaseOrderStatus.Draft,
            TotalAmount = request.Lines.Sum(l => l.Quantity * l.UnitPrice),
            Lines = request.Lines.Select(l => new PurchaseOrderLine
            {
                ItemId = l.ItemId,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice
            }).ToList()
        };

        _context.PurchaseOrders.Add(po);
        await _context.SaveChangesAsync(cancellationToken);

        return po.Id;
    }
}
