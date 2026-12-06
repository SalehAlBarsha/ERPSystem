using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Common.Models;
using ERPSystem.Application.Inventory.PhysicalCounts.DTOs;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.PhysicalCounts.Queries;

public class GetPhysicalCountsQuery : IRequest<PagedResult<PhysicalCountDto>>
{
    public int? WarehouseId { get; set; }
    public PhysicalCountStatus? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 10;
}

public class GetPhysicalCountsQueryHandler : IRequestHandler<GetPhysicalCountsQuery, PagedResult<PhysicalCountDto>>
{
    private readonly IERPDbContext _context;
    public GetPhysicalCountsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<PhysicalCountDto>> Handle(GetPhysicalCountsQuery request, CancellationToken cancellationToken)
    {
        if (request.PageSize < 1) request.PageSize = 10;
        if (request.PageSize > 200) request.PageSize = 200;
        if (request.PageNumber < 0) request.PageNumber = 0;

        var query = _context.PhysicalCounts
            .AsNoTracking()
            .Include(c => c.Warehouse)
            .AsQueryable();

        if (request.WarehouseId.HasValue)
            query = query.Where(c => c.WarehouseId == request.WarehouseId);

        if (request.Status.HasValue)
            query = query.Where(c => c.Status == request.Status);

        if (request.FromDate.HasValue)
            query = query.Where(c => c.CountDate >= request.FromDate);

        if (request.ToDate.HasValue)
            query = query.Where(c => c.CountDate <= request.ToDate);

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(c => c.CountDate)
            .Skip(request.PageNumber * request.PageSize)
            .Take(request.PageSize)
            .Select(c => new PhysicalCountDto
            {
                Id = c.Id,
                CountNumber = c.CountNumber,
                WarehouseId = c.WarehouseId,
                WarehouseName = c.Warehouse.NameAr,
                CountDate = c.CountDate,
                Status = c.Status,
                Description = c.Description,
                Notes = c.Notes,
                ApprovedAt = c.ApprovedAt,
                ApprovedBy = c.ApprovedBy,
                AdjustmentMovementId = c.AdjustmentMovementId,
                CreatedAt = c.CreatedAt,
                CreatedBy = c.CreatedBy,
                TotalItemsCount = c.Lines.Count(),
                TotalVarianceCount = c.Lines.Sum(l => (decimal?)(l.CountedQuantity - l.SystemQuantity)) ?? 0m
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<PhysicalCountDto>(items, total, request.PageNumber, request.PageSize);
    }
}

public class GetPhysicalCountByIdQuery : IRequest<PhysicalCountDto?>
{
    public int Id { get; set; }
}

public class GetPhysicalCountByIdQueryHandler : IRequestHandler<GetPhysicalCountByIdQuery, PhysicalCountDto?>
{
    private readonly IERPDbContext _context;
    public GetPhysicalCountByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PhysicalCountDto?> Handle(GetPhysicalCountByIdQuery request, CancellationToken cancellationToken)
    {
        var count = await _context.PhysicalCounts
            .AsNoTracking()
            .Include(c => c.Warehouse)
            .Include(c => c.Lines).ThenInclude(l => l.Item)
            .Include(c => c.Lines).ThenInclude(l => l.ItemBatch)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (count == null) return null;

        var uomIds = count.Lines.Select(l => l.Item.PrimaryUOMId).Distinct().ToList();
        var uomNames = await _context.UnitsOfMeasure
            .AsNoTracking()
            .Where(u => uomIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.NameAr, cancellationToken);

        return new PhysicalCountDto
        {
            Id = count.Id,
            CountNumber = count.CountNumber,
            WarehouseId = count.WarehouseId,
            WarehouseName = count.Warehouse.NameAr,
            CountDate = count.CountDate,
            Status = count.Status,
            Description = count.Description,
            Notes = count.Notes,
            ApprovedAt = count.ApprovedAt,
            ApprovedBy = count.ApprovedBy,
            AdjustmentMovementId = count.AdjustmentMovementId,
            CreatedAt = count.CreatedAt,
            CreatedBy = count.CreatedBy,
            Lines = count.Lines.Select(l => new PhysicalCountLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item.ItemCode,
                ItemName = l.Item.NameAr,
                UOMName = uomNames.TryGetValue(l.Item.PrimaryUOMId, out var uomName) ? uomName : "",
                SystemQuantity = l.SystemQuantity,
                CountedQuantity = l.CountedQuantity,
                UnitCost = l.UnitCost,
                Notes = l.Notes,
                ItemBatchId = l.ItemBatchId,
                BatchNumber = l.ItemBatch?.BatchNumber
            }).ToList()
        };
    }
}
