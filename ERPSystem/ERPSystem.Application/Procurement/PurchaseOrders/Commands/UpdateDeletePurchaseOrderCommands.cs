using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.PurchaseOrders.Commands;

public class UpdatePurchaseOrderCommand : IRequest<bool>
{
    public int Id { get; set; }
    public DateTime OrderDate { get; set; }
    public DateTime ExpectedDeliveryDate { get; set; }
    public int VendorId { get; set; }
    public int? PurchaseRequestId { get; set; }
    public int? SupplierQuotationId { get; set; }
    public decimal TaxAmount { get; set; }
    public string? PaymentTerms { get; set; }
    public string? Notes { get; set; }

    public List<UpdatePurchaseOrderLineCommand> Lines { get; set; } = new();
}

public class UpdatePurchaseOrderLineCommand
{
    public int ItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class UpdatePurchaseOrderCommandHandler : IRequestHandler<UpdatePurchaseOrderCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePurchaseOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        var po = await _context.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("أمر الشراء غير موجود.");

        if (po.Status != PurchaseOrderStatus.Draft)
            throw new Exception("لا يمكن تعديل أمر الشراء إلا إذا كان في حالة مسودة.");

        po.OrderDate = request.OrderDate;
        po.ExpectedDeliveryDate = request.ExpectedDeliveryDate;
        po.VendorId = request.VendorId;
        po.PurchaseRequestId = request.PurchaseRequestId;
        po.SupplierQuotationId = request.SupplierQuotationId;
        po.TaxAmount = request.TaxAmount;
        po.PaymentTerms = request.PaymentTerms;
        po.Notes = request.Notes;
        po.UpdatedAt = DateTime.UtcNow;

        _context.PurchaseOrderLines.RemoveRange(po.Lines);

        po.Lines = request.Lines.Select(l => new PurchaseOrderLine
        {
            ItemId = l.ItemId,
            Quantity = l.Quantity,
            UnitPrice = l.UnitPrice
        }).ToList();
        
        po.TotalAmount = po.Lines.Sum(l => l.Quantity * l.UnitPrice);

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeletePurchaseOrderCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeletePurchaseOrderCommandHandler : IRequestHandler<DeletePurchaseOrderCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeletePurchaseOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeletePurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        var po = await _context.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("أمر الشراء غير موجود.");

        if (po.Status != PurchaseOrderStatus.Draft)
            throw new Exception("لا يمكن حذف أمر الشراء إلا إذا كان في حالة مسودة.");

        _context.PurchaseOrderLines.RemoveRange(po.Lines);
        _context.PurchaseOrders.Remove(po);
        
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class UpdatePurchaseOrderStatusCommand : IRequest<bool>
{
    public int Id { get; set; }
    public PurchaseOrderStatus NewStatus { get; set; }
}

public class UpdatePurchaseOrderStatusCommandHandler : IRequestHandler<UpdatePurchaseOrderStatusCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePurchaseOrderStatusCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePurchaseOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var po = await _context.PurchaseOrders
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("أمر الشراء غير موجود.");
        
        po.Status = request.NewStatus;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
