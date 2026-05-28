using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Procurement.GoodsReceipts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.GoodsReceipts.Queries;

public class GetGoodsReceiptsQuery : IRequest<List<GoodsReceiptDto>>
{
}

public class GetGoodsReceiptsQueryHandler : IRequestHandler<GetGoodsReceiptsQuery, List<GoodsReceiptDto>>
{
    private readonly IERPDbContext _context;
    public GetGoodsReceiptsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<GoodsReceiptDto>> Handle(GetGoodsReceiptsQuery request, CancellationToken cancellationToken)
    {
        return await _context.GoodsReceipts
            .AsNoTracking()
            .Include(g => g.Vendor)
            .Include(g => g.Warehouse)
            .OrderByDescending(g => g.ReceiptDate)
            .Select(g => new GoodsReceiptDto
            {
                Id = g.Id,
                ReceiptNumber = g.ReceiptNumber,
                ReceiptDate = g.ReceiptDate,
                VendorId = g.VendorId,
                VendorName = g.Vendor.NameAr,
                WarehouseId = g.WarehouseId,
                WarehouseName = g.Warehouse.NameAr,
                PurchaseOrderId = g.PurchaseOrderId,
                ReceivedBy = g.ReceivedBy,
                Status = g.Status,
                Notes = g.Notes
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetGoodsReceiptByIdQuery : IRequest<GoodsReceiptDto>
{
    public int Id { get; set; }
}

public class GetGoodsReceiptByIdQueryHandler : IRequestHandler<GetGoodsReceiptByIdQuery, GoodsReceiptDto>
{
    private readonly IERPDbContext _context;
    public GetGoodsReceiptByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<GoodsReceiptDto> Handle(GetGoodsReceiptByIdQuery request, CancellationToken cancellationToken)
    {
        var gr = await _context.GoodsReceipts
            .AsNoTracking()
            .Include(g => g.Vendor)
            .Include(g => g.Warehouse)
            .Include(g => g.Lines)
                .ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(g => g.Id == request.Id, cancellationToken)
            ?? throw new Exception("محضر الاستلام غير موجود.");

        return new GoodsReceiptDto
        {
            Id = gr.Id,
            ReceiptNumber = gr.ReceiptNumber,
            ReceiptDate = gr.ReceiptDate,
            VendorId = gr.VendorId,
            VendorName = gr.Vendor.NameAr,
            WarehouseId = gr.WarehouseId,
            WarehouseName = gr.Warehouse.NameAr,
            PurchaseOrderId = gr.PurchaseOrderId,
            ReceivedBy = gr.ReceivedBy,
            Status = gr.Status,
            Notes = gr.Notes,
            Lines = gr.Lines.Select(l => new GoodsReceiptLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item.ItemCode,
                ItemName = l.Item.NameAr,
                ReceivedQuantity = l.ReceivedQuantity,
                Notes = l.Notes
            }).ToList()
        };
    }
}
