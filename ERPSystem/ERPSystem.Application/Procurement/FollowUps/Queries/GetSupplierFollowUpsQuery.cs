using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Procurement.FollowUps.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.FollowUps.Queries;

public class GetSupplierFollowUpsQuery : IRequest<List<SupplierFollowUpDto>>
{
}

public class GetSupplierFollowUpsQueryHandler : IRequestHandler<GetSupplierFollowUpsQuery, List<SupplierFollowUpDto>>
{
    private readonly IERPDbContext _context;
    public GetSupplierFollowUpsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SupplierFollowUpDto>> Handle(GetSupplierFollowUpsQuery request, CancellationToken cancellationToken)
    {
        return await _context.SupplierFollowUps
            .AsNoTracking()
            .Include(f => f.Vendor)
            .Include(f => f.PurchaseOrder)
            .OrderByDescending(f => f.FollowUpDate)
            .Select(f => new SupplierFollowUpDto
            {
                Id = f.Id,
                VendorId = f.VendorId,
                VendorName = f.Vendor.NameAr,
                PurchaseOrderId = f.PurchaseOrderId,
                PurchaseOrderNumber = f.PurchaseOrder != null ? f.PurchaseOrder.OrderNumber : string.Empty,
                FollowUpDate = f.FollowUpDate,
                Notes = f.Notes,
                CreatedBy = f.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }
}
