using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Procurement.SupplierQuotations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.SupplierQuotations.Queries;

public class GetSupplierQuotationsQuery : IRequest<List<SupplierQuotationDto>>
{
}

public class GetSupplierQuotationsQueryHandler : IRequestHandler<GetSupplierQuotationsQuery, List<SupplierQuotationDto>>
{
    private readonly IERPDbContext _context;
    public GetSupplierQuotationsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SupplierQuotationDto>> Handle(GetSupplierQuotationsQuery request, CancellationToken cancellationToken)
    {
        return await _context.SupplierQuotations
            .AsNoTracking()
            .Include(q => q.Vendor)
            .OrderByDescending(q => q.QuotationDate)
            .Select(q => new SupplierQuotationDto
            {
                Id = q.Id,
                QuotationNumber = q.QuotationNumber,
                QuotationDate = q.QuotationDate,
                ValidUntil = q.ValidUntil,
                VendorId = q.VendorId,
                VendorName = q.Vendor.NameAr,
                PurchaseRequestId = q.PurchaseRequestId,
                TotalAmount = q.TotalAmount,
                Status = q.Status,
                Notes = q.Notes,
                CreatedBy = q.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetSupplierQuotationByIdQuery : IRequest<SupplierQuotationDto>
{
    public int Id { get; set; }
}

public class GetSupplierQuotationByIdQueryHandler : IRequestHandler<GetSupplierQuotationByIdQuery, SupplierQuotationDto>
{
    private readonly IERPDbContext _context;
    public GetSupplierQuotationByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<SupplierQuotationDto> Handle(GetSupplierQuotationByIdQuery request, CancellationToken cancellationToken)
    {
        var q = await _context.SupplierQuotations
            .AsNoTracking()
            .Include(x => x.Vendor)
            .Include(x => x.Lines)
                .ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
            ?? throw new Exception("عرض السعر غير موجود.");

        return new SupplierQuotationDto
        {
            Id = q.Id,
            QuotationNumber = q.QuotationNumber,
            QuotationDate = q.QuotationDate,
            ValidUntil = q.ValidUntil,
            VendorId = q.VendorId,
            VendorName = q.Vendor.NameAr,
            PurchaseRequestId = q.PurchaseRequestId,
            TotalAmount = q.TotalAmount,
            Status = q.Status,
            Notes = q.Notes,
            CreatedBy = q.CreatedBy,
            Lines = q.Lines.Select(l => new SupplierQuotationLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item.ItemCode,
                ItemName = l.Item.NameAr,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice
            }).ToList()
        };
    }
}
