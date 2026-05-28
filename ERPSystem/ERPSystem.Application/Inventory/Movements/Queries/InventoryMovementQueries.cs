using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Movements.DTOs;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Movements.Queries;

public class GetInventoryMovementsQuery : IRequest<List<InventoryMovementDto>>
{
    public MovementType? MovementType { get; set; }
    public MovementStatus? Status { get; set; }
    public int? WarehouseId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Search { get; set; }
}

public class GetInventoryMovementsQueryHandler : IRequestHandler<GetInventoryMovementsQuery, List<InventoryMovementDto>>
{
    private readonly IERPDbContext _context;
    public GetInventoryMovementsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<InventoryMovementDto>> Handle(GetInventoryMovementsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.InventoryMovements
            .AsNoTracking()
            .Include(m => m.Warehouse)
            .Include(m => m.DestinationWarehouse)
            .Include(m => m.Vendor)
            .Include(m => m.Customer)
            .Include(m => m.JournalEntry)
            .Include(m => m.Lines)
            .AsQueryable();

        if (request.MovementType.HasValue)
            query = query.Where(m => m.MovementType == request.MovementType);
        if (request.Status.HasValue)
            query = query.Where(m => m.Status == request.Status);
        if (request.WarehouseId.HasValue)
            query = query.Where(m => m.WarehouseId == request.WarehouseId || m.DestinationWarehouseId == request.WarehouseId);
        if (request.FromDate.HasValue)
            query = query.Where(m => m.MovementDate >= request.FromDate);
        if (request.ToDate.HasValue)
            query = query.Where(m => m.MovementDate <= request.ToDate);
        if (!string.IsNullOrWhiteSpace(request.Search))
            query = query.Where(m => m.MovementNumber.Contains(request.Search) || (m.Description != null && m.Description.Contains(request.Search)));

        return await query
            .OrderByDescending(m => m.MovementDate)
            .ThenByDescending(m => m.Id)
            .Take(500)
            .Select(m => new InventoryMovementDto
            {
                Id = m.Id,
                MovementNumber = m.MovementNumber,
                MovementType = m.MovementType,
                Status = m.Status,
                MovementDate = m.MovementDate,
                Description = m.Description,
                Reference = m.Reference,
                WarehouseId = m.WarehouseId,
                WarehouseName = m.Warehouse.NameAr,
                DestinationWarehouseId = m.DestinationWarehouseId,
                DestinationWarehouseName = m.DestinationWarehouse != null ? m.DestinationWarehouse.NameAr : null,
                IssueReason = m.IssueReason,
                AdditionReason = m.AdditionReason,
                VendorId = m.VendorId,
                VendorName = m.Vendor != null ? m.Vendor.NameAr : null,
                CustomerId = m.CustomerId,
                CustomerName = m.Customer != null ? m.Customer.NameAr : null,
                JournalEntryId = m.JournalEntryId,
                JournalEntryNumber = m.JournalEntry != null ? m.JournalEntry.EntryNumber : null,
                ApprovedAt = m.ApprovedAt,
                ApprovedBy = m.ApprovedBy,
                RejectedAt = m.RejectedAt,
                RejectedBy = m.RejectedBy,
                RejectionReason = m.RejectionReason,
                TotalQuantity = m.Lines.Sum(l => l.Quantity),
                TotalCost = m.Lines.Sum(l => l.TotalCost),
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetInventoryMovementByIdQuery : IRequest<InventoryMovementDto?>
{
    public int Id { get; set; }
}

public class GetInventoryMovementByIdQueryHandler : IRequestHandler<GetInventoryMovementByIdQuery, InventoryMovementDto?>
{
    private readonly IERPDbContext _context;
    public GetInventoryMovementByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<InventoryMovementDto?> Handle(GetInventoryMovementByIdQuery request, CancellationToken cancellationToken)
    {
        var m = await _context.InventoryMovements
            .AsNoTracking()
            .Include(m => m.Warehouse)
            .Include(m => m.DestinationWarehouse)
            .Include(m => m.Vendor)
            .Include(m => m.Customer)
            .Include(m => m.JournalEntry)
            .Include(m => m.Lines).ThenInclude(l => l.Item).ThenInclude(i => i.PrimaryUOM)
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken);

        if (m == null) return null;

        return new InventoryMovementDto
        {
            Id = m.Id,
            MovementNumber = m.MovementNumber,
            MovementType = m.MovementType,
            Status = m.Status,
            MovementDate = m.MovementDate,
            Description = m.Description,
            Reference = m.Reference,
            WarehouseId = m.WarehouseId,
            WarehouseName = m.Warehouse.NameAr,
            DestinationWarehouseId = m.DestinationWarehouseId,
            DestinationWarehouseName = m.DestinationWarehouse?.NameAr,
            BinLocation = m.BinLocation,
            DestinationBinLocation = m.DestinationBinLocation,
            IssueReason = m.IssueReason,
            AdditionReason = m.AdditionReason,
            VendorId = m.VendorId,
            VendorName = m.Vendor?.NameAr,
            CustomerId = m.CustomerId,
            CustomerName = m.Customer?.NameAr,
            JournalEntryId = m.JournalEntryId,
            JournalEntryNumber = m.JournalEntry?.EntryNumber,
            ApprovedAt = m.ApprovedAt,
            ApprovedBy = m.ApprovedBy,
            RejectedAt = m.RejectedAt,
            RejectedBy = m.RejectedBy,
            RejectionReason = m.RejectionReason,
            TotalQuantity = m.Lines.Sum(l => l.Quantity),
            TotalCost = m.Lines.Sum(l => l.TotalCost),
            CreatedAt = m.CreatedAt,
            Lines = m.Lines.OrderBy(l => l.LineOrder).Select(l => new InventoryMovementLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item.ItemCode,
                ItemName = l.Item.NameAr,
                UOMName = l.Item.PrimaryUOM.NameAr,
                Quantity = l.Quantity,
                UnitCost = l.UnitCost,
                TotalCost = l.TotalCost,
                BinLocation = l.BinLocation,
                LineOrder = l.LineOrder,
                Notes = l.Notes
            }).ToList()
        };
    }
}

public class GetPendingTransfersQuery : IRequest<List<InventoryMovementDto>> { }

public class GetPendingTransfersQueryHandler : IRequestHandler<GetPendingTransfersQuery, List<InventoryMovementDto>>
{
    private readonly IERPDbContext _context;
    public GetPendingTransfersQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<InventoryMovementDto>> Handle(GetPendingTransfersQuery request, CancellationToken cancellationToken)
    {
        return await _context.InventoryMovements
            .AsNoTracking()
            .Include(m => m.Warehouse)
            .Include(m => m.DestinationWarehouse)
            .Include(m => m.Lines)
            .Where(m => m.MovementType == MovementType.StockTransfer && m.Status == MovementStatus.Pending)
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new InventoryMovementDto
            {
                Id = m.Id,
                MovementNumber = m.MovementNumber,
                MovementType = m.MovementType,
                Status = m.Status,
                MovementDate = m.MovementDate,
                Description = m.Description,
                WarehouseId = m.WarehouseId,
                WarehouseName = m.Warehouse.NameAr,
                DestinationWarehouseId = m.DestinationWarehouseId,
                DestinationWarehouseName = m.DestinationWarehouse != null ? m.DestinationWarehouse.NameAr : null,
                TotalQuantity = m.Lines.Sum(l => l.Quantity),
                TotalCost = m.Lines.Sum(l => l.TotalCost),
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }
}
