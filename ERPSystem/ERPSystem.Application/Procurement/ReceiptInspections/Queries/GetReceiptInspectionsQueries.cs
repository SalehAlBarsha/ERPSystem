using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Procurement.ReceiptInspections.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.ReceiptInspections.Queries;

public class GetReceiptInspectionsQuery : IRequest<List<ReceiptInspectionDto>>
{
}

public class GetReceiptInspectionsQueryHandler : IRequestHandler<GetReceiptInspectionsQuery, List<ReceiptInspectionDto>>
{
    private readonly IERPDbContext _context;
    public GetReceiptInspectionsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ReceiptInspectionDto>> Handle(GetReceiptInspectionsQuery request, CancellationToken cancellationToken)
    {
        return await _context.ReceiptInspections
            .AsNoTracking()
            .Include(r => r.GoodsReceipt)
            .Include(r => r.InspectorEmployee)
            .OrderByDescending(r => r.InspectionDate)
            .Select(r => new ReceiptInspectionDto
            {
                Id = r.Id,
                InspectionNumber = r.InspectionNumber,
                InspectionDate = r.InspectionDate,
                GoodsReceiptId = r.GoodsReceiptId,
                GoodsReceiptNumber = r.GoodsReceipt.ReceiptNumber,
                InspectorEmployeeId = r.InspectorEmployeeId,
                InspectorName = r.InspectorEmployee != null ? $"{r.InspectorEmployee.FirstNameAr} {r.InspectorEmployee.LastNameAr}" : null,
                OverallResult = r.Status,
                Notes = r.Notes
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetReceiptInspectionByIdQuery : IRequest<ReceiptInspectionDto>
{
    public int Id { get; set; }
}

public class GetReceiptInspectionByIdQueryHandler : IRequestHandler<GetReceiptInspectionByIdQuery, ReceiptInspectionDto>
{
    private readonly IERPDbContext _context;
    public GetReceiptInspectionByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<ReceiptInspectionDto> Handle(GetReceiptInspectionByIdQuery request, CancellationToken cancellationToken)
    {
        var ri = await _context.ReceiptInspections
            .AsNoTracking()
            .Include(r => r.GoodsReceipt)
            .Include(r => r.InspectorEmployee)
            .Include(r => r.Lines)
                .ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
            ?? throw new Exception("تقرير الفحص غير موجود.");

        return new ReceiptInspectionDto
        {
            Id = ri.Id,
            InspectionNumber = ri.InspectionNumber,
            InspectionDate = ri.InspectionDate,
            GoodsReceiptId = ri.GoodsReceiptId,
            GoodsReceiptNumber = ri.GoodsReceipt.ReceiptNumber,
            InspectorEmployeeId = ri.InspectorEmployeeId,
            InspectorName = ri.InspectorEmployee != null ? $"{ri.InspectorEmployee.FirstNameAr} {ri.InspectorEmployee.LastNameAr}" : null,
            OverallResult = ri.Status,
            Notes = ri.Notes,
            Lines = ri.Lines.Select(l => new ReceiptInspectionLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item.ItemCode,
                ItemName = l.Item.NameAr,
                InspectedQuantity = l.InspectedQuantity,
                AcceptedQuantity = l.AcceptedQuantity,
                RejectionReason = l.RejectionReason
            }).ToList()
        };
    }
}
