using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Procurement.PurchaseRequests.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.PurchaseRequests.Queries;

public class GetPurchaseRequestsQuery : IRequest<List<PurchaseRequestDto>>
{
}

public class GetPurchaseRequestsQueryHandler : IRequestHandler<GetPurchaseRequestsQuery, List<PurchaseRequestDto>>
{
    private readonly IERPDbContext _context;
    public GetPurchaseRequestsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PurchaseRequestDto>> Handle(GetPurchaseRequestsQuery request, CancellationToken cancellationToken)
    {
        return await _context.PurchaseRequests
            .AsNoTracking()
            .OrderByDescending(p => p.RequestDate)
            .Select(p => new PurchaseRequestDto
            {
                Id = p.Id,
                RequestNumber = p.RequestNumber,
                RequestDate = p.RequestDate,
                DepartmentId = p.DepartmentId,
                Department = p.Department != null ? p.Department.NameAr : null,
                ExpectedDate = p.ExpectedDate,
                Status = p.Status,
                Notes = p.Notes,
                CreatedBy = p.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetPurchaseRequestByIdQuery : IRequest<PurchaseRequestDto>
{
    public int Id { get; set; }
}

public class GetPurchaseRequestByIdQueryHandler : IRequestHandler<GetPurchaseRequestByIdQuery, PurchaseRequestDto>
{
    private readonly IERPDbContext _context;
    public GetPurchaseRequestByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PurchaseRequestDto> Handle(GetPurchaseRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var pr = await _context.PurchaseRequests
            .AsNoTracking()
            .Include(p => p.Department)
            .Include(p => p.Lines)
                .ThenInclude(l => l.Item)
            .Include(p => p.Lines)
                .ThenInclude(l => l.UnitOfMeasure)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("طلب الشراء غير موجود.");

        return new PurchaseRequestDto
        {
            Id = pr.Id,
            RequestNumber = pr.RequestNumber,
            RequestDate = pr.RequestDate,
            DepartmentId = pr.DepartmentId,
            Department = pr.Department != null ? pr.Department.NameAr : null,
            ExpectedDate = pr.ExpectedDate,
            Status = pr.Status,
            Notes = pr.Notes,
            CreatedBy = pr.CreatedBy,
            Lines = pr.Lines.Select(l => new PurchaseRequestLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item.ItemCode,
                ItemName = l.Item.NameAr,
                Description = l.Description,
                Quantity = l.Quantity,
                UnitOfMeasureId = l.UnitOfMeasureId,
                UOMName = l.UnitOfMeasure.NameAr
            }).ToList()
        };
    }
}
