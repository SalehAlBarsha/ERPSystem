using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Common.Models;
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
            .Include(g => g.ReceivedByEmployee)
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
                ReceivedByEmployeeId = g.ReceivedByEmployeeId,
                ReceivedBy = g.ReceivedByEmployee != null ? $"{g.ReceivedByEmployee.FirstNameAr} {g.ReceivedByEmployee.LastNameAr}" : null,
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
            .Include(g => g.ReceivedByEmployee)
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
            ReceivedByEmployeeId = gr.ReceivedByEmployeeId,
            ReceivedBy = gr.ReceivedByEmployee != null ? $"{gr.ReceivedByEmployee.FirstNameAr} {gr.ReceivedByEmployee.LastNameAr}" : null,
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

public class GetGoodsReceiptsPagedQuery : IRequest<PagedResult<GoodsReceiptDto>>
{
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 10;
    public string? SortLabel { get; set; }
    public string? SortDirection { get; set; }
}

public class GetGoodsReceiptsPagedQueryHandler : IRequestHandler<GetGoodsReceiptsPagedQuery, PagedResult<GoodsReceiptDto>>
{
    private readonly IERPDbContext _context;
    public GetGoodsReceiptsPagedQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<GoodsReceiptDto>> Handle(GetGoodsReceiptsPagedQuery request, CancellationToken cancellationToken)
    {
        var query = _context.GoodsReceipts
            .Include(g => g.Vendor)
            .Include(g => g.Warehouse)
            .Include(g => g.ReceivedByEmployee)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            query = query.Where(g => g.ReceiptNumber.Contains(request.Search) ||
                                     (g.Vendor.NameAr != null && g.Vendor.NameAr.Contains(request.Search)) ||
                                     (g.Warehouse.NameAr != null && g.Warehouse.NameAr.Contains(request.Search)) ||
                                     (g.Notes != null && g.Notes.Contains(request.Search)));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.SortLabel))
        {
            query = request.SortLabel switch
            {
                "ReceiptNumber" => request.SortDirection == "Descending" ? query.OrderByDescending(g => g.ReceiptNumber) : query.OrderBy(g => g.ReceiptNumber),
                "ReceiptDate" => request.SortDirection == "Descending" ? query.OrderByDescending(g => g.ReceiptDate) : query.OrderBy(g => g.ReceiptDate),
                "VendorName" => request.SortDirection == "Descending" ? query.OrderByDescending(g => g.Vendor.NameAr) : query.OrderBy(g => g.Vendor.NameAr),
                "WarehouseName" => request.SortDirection == "Descending" ? query.OrderByDescending(g => g.Warehouse.NameAr) : query.OrderBy(g => g.Warehouse.NameAr),
                _ => request.SortDirection == "Descending" ? query.OrderByDescending(g => g.ReceiptDate) : query.OrderBy(g => g.ReceiptDate)
            };
        }
        else
        {
            query = query.OrderByDescending(g => g.ReceiptDate).ThenByDescending(g => g.Id);
        }

        var itemsQuery = query;
        if (request.PageSize > 0)
        {
            itemsQuery = itemsQuery.Skip(request.PageNumber * request.PageSize).Take(request.PageSize);
        }

        var mapped = await itemsQuery.Select(g => new GoodsReceiptDto
        {
            Id = g.Id,
            ReceiptNumber = g.ReceiptNumber,
            ReceiptDate = g.ReceiptDate,
            VendorId = g.VendorId,
            VendorName = g.Vendor.NameAr,
            WarehouseId = g.WarehouseId,
            WarehouseName = g.Warehouse.NameAr,
            PurchaseOrderId = g.PurchaseOrderId,
            ReceivedByEmployeeId = g.ReceivedByEmployeeId,
            ReceivedBy = g.ReceivedByEmployee != null ? $"{g.ReceivedByEmployee.FirstNameAr} {g.ReceivedByEmployee.LastNameAr}" : null,
            Status = g.Status,
            Notes = g.Notes
        }).ToListAsync(cancellationToken);

        return new PagedResult<GoodsReceiptDto>(mapped, totalItems, request.PageNumber, request.PageSize);
    }
}

