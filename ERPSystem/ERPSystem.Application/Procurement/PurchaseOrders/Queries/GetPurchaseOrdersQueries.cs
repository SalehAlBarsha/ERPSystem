using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Procurement.PurchaseOrders.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.PurchaseOrders.Queries;

public class GetPurchaseOrdersQuery : IRequest<List<PurchaseOrderDto>>
{
}

public class GetPurchaseOrdersQueryHandler : IRequestHandler<GetPurchaseOrdersQuery, List<PurchaseOrderDto>>
{
    private readonly IERPDbContext _context;
    public GetPurchaseOrdersQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PurchaseOrderDto>> Handle(GetPurchaseOrdersQuery request, CancellationToken cancellationToken)
    {
        return await _context.PurchaseOrders
            .AsNoTracking()
            .Include(p => p.Vendor)
            .OrderByDescending(p => p.OrderDate)
            .Select(p => new PurchaseOrderDto
            {
                Id = p.Id,
                OrderNumber = p.OrderNumber,
                OrderDate = p.OrderDate,
                ExpectedDeliveryDate = p.ExpectedDeliveryDate,
                VendorId = p.VendorId,
                VendorName = p.Vendor.NameAr,
                PurchaseRequestId = p.PurchaseRequestId,
                SupplierQuotationId = p.SupplierQuotationId,
                TotalAmount = p.TotalAmount,
                TaxAmount = p.TaxAmount,
                Status = p.Status,
                PaymentTerms = p.PaymentTerms,
                Notes = p.Notes,
                CreatedBy = p.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetPurchaseOrderByIdQuery : IRequest<PurchaseOrderDto>
{
    public int Id { get; set; }
}

public class GetPurchaseOrderByIdQueryHandler : IRequestHandler<GetPurchaseOrderByIdQuery, PurchaseOrderDto>
{
    private readonly IERPDbContext _context;
    public GetPurchaseOrderByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PurchaseOrderDto> Handle(GetPurchaseOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var po = await _context.PurchaseOrders
            .AsNoTracking()
            .Include(p => p.Vendor)
            .Include(p => p.Lines)
                .ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("أمر الشراء غير موجود.");

        return new PurchaseOrderDto
        {
            Id = po.Id,
            OrderNumber = po.OrderNumber,
            OrderDate = po.OrderDate,
            ExpectedDeliveryDate = po.ExpectedDeliveryDate,
            VendorId = po.VendorId,
            VendorName = po.Vendor.NameAr,
            PurchaseRequestId = po.PurchaseRequestId,
            SupplierQuotationId = po.SupplierQuotationId,
            TotalAmount = po.TotalAmount,
            TaxAmount = po.TaxAmount,
            Status = po.Status,
            PaymentTerms = po.PaymentTerms,
            Notes = po.Notes,
            CreatedBy = po.CreatedBy,
            Lines = po.Lines.Select(l => new PurchaseOrderLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item.ItemCode,
                ItemName = l.Item.NameAr,
                Quantity = l.Quantity,
                ReceivedQuantity = l.ReceivedQuantity,
                UnitPrice = l.UnitPrice
            }).ToList()
        };
    }
}
