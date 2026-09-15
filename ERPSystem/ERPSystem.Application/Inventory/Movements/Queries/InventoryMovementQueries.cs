using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Common.Models;
using ERPSystem.Application.Inventory.Movements.DTOs;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Movements.Queries;

public class GetInventoryMovementsQuery : IRequest<List<InventoryMovementDto>>
{
    public MovementType? MovementType { get; set; }
    public List<MovementType>? MovementTypes { get; set; }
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
            .Include(m => m.CostCenter)
            .Include(m => m.Lines)
            .AsQueryable();

        if (request.MovementTypes != null && request.MovementTypes.Any())
            query = query.Where(m => request.MovementTypes.Contains(m.MovementType));
        else if (request.MovementType.HasValue)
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
                CostCenterId = m.CostCenterId,
                CostCenterName = m.CostCenter != null ? m.CostCenter.NameAr : null,
                ApprovedAt = m.ApprovedAt,
                ApprovedBy = m.ApprovedBy,
                RejectedAt = m.RejectedAt,
                RejectedBy = m.RejectedBy,
                RejectionReason = m.RejectionReason,
                TotalQuantity = m.Lines.Sum(l => (decimal?)l.Quantity) ?? 0m,
                TotalCost = m.Lines.Sum(l => (decimal?)l.TotalCost) ?? 0m,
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
            .Include(m => m.CostCenter)
            .Include(m => m.Lines).ThenInclude(l => l.Item).ThenInclude(i => i.PrimaryUOM)
            .Include(m => m.Lines).ThenInclude(l => l.ItemBatch)
            .Include(m => m.Lines).ThenInclude(l => l.SerialLinks).ThenInclude(s => s.ItemSerial)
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
            CostCenterId = m.CostCenterId,
            CostCenterName = m.CostCenter?.NameAr,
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
                UnitOfMeasureId = l.Item.PrimaryUOMId,
                Quantity = l.Quantity,
                UnitCost = l.UnitCost,
                TotalCost = l.TotalCost,
                BinLocation = l.BinLocation,
                LineOrder = l.LineOrder,
                Notes = l.Notes,
                ItemBatchId = l.ItemBatchId,
                BatchNumber = l.ItemBatch?.BatchNumber,
                ExpiryDate = l.ItemBatch?.ExpiryDate,
                SerialNumbers = l.SerialLinks.Select(s => s.ItemSerial.SerialNumber).ToList(),
                IsShortage = l.IsShortage
            }).ToList()
        };
    }
}

public class GetSuggestedBatchesQuery : IRequest<List<SuggestedBatchDto>>
{
    public int ItemId { get; set; }
    public int WarehouseId { get; set; }
    public decimal Quantity { get; set; }
}

public class SuggestedBatchDto
{
    public int BatchId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public DateTime? ExpiryDate { get; set; }
    public decimal AvailableQuantity { get; set; }
    public decimal SuggestedQuantity { get; set; }
}

public class GetSuggestedBatchesQueryHandler : IRequestHandler<GetSuggestedBatchesQuery, List<SuggestedBatchDto>>
{
    private readonly IERPDbContext _context;
    public GetSuggestedBatchesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SuggestedBatchDto>> Handle(GetSuggestedBatchesQuery request, CancellationToken cancellationToken)
    {
        var balances = await _context.ItemBatchBalances
            .Include(b => b.ItemBatch)
            .Where(b => b.ItemBatch.ItemId == request.ItemId && b.WarehouseId == request.WarehouseId && b.Quantity > 0)
            .ToListAsync(cancellationToken);

        var sortedBalances = balances
            .OrderBy(b => b.ItemBatch.ExpiryDate == null)
            .ThenBy(b => b.ItemBatch.ExpiryDate)
            .ThenBy(b => b.ItemBatch.Id)
            .ToList();

        var suggestions = new List<SuggestedBatchDto>();
        decimal remainingQty = request.Quantity;

        foreach (var bal in sortedBalances)
        {
            if (remainingQty <= 0)
                break;

            decimal available = bal.Quantity - bal.ReservedQuantity;
            if (available <= 0)
                continue;

            decimal take = Math.Min(available, remainingQty);
            suggestions.Add(new SuggestedBatchDto
            {
                BatchId = bal.ItemBatchId,
                BatchNumber = bal.ItemBatch.BatchNumber,
                ExpiryDate = bal.ItemBatch.ExpiryDate,
                AvailableQuantity = available,
                SuggestedQuantity = take
            });

            remainingQty -= take;
        }

        return suggestions;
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
                TotalQuantity = m.Lines.Sum(l => (decimal?)l.Quantity) ?? 0m,
                TotalCost = m.Lines.Sum(l => (decimal?)l.TotalCost) ?? 0m,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetInventoryMovementsPagedQuery : IRequest<PagedResult<InventoryMovementDto>>
{
    public MovementType? MovementType { get; set; }
    public List<MovementType>? MovementTypes { get; set; }
    public MovementStatus? Status { get; set; }
    public int? WarehouseId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 10;
    public string? SortLabel { get; set; }
    public string? SortDirection { get; set; }
}

public class GetInventoryMovementsPagedQueryHandler : IRequestHandler<GetInventoryMovementsPagedQuery, PagedResult<InventoryMovementDto>>
{
    private readonly IERPDbContext _context;
    public GetInventoryMovementsPagedQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<InventoryMovementDto>> Handle(GetInventoryMovementsPagedQuery request, CancellationToken cancellationToken)
    {
        var query = _context.InventoryMovements
            .AsNoTracking()
            .Include(m => m.Warehouse)
            .Include(m => m.DestinationWarehouse)
            .Include(m => m.Vendor)
            .Include(m => m.Customer)
            .Include(m => m.JournalEntry)
            .Include(m => m.CostCenter)
            .Include(m => m.Lines)
            .AsQueryable();

        if (request.MovementTypes != null && request.MovementTypes.Any())
            query = query.Where(m => request.MovementTypes.Contains(m.MovementType));
        else if (request.MovementType.HasValue)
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

        var totalItems = await query.CountAsync(cancellationToken);

        // Sorting
        if (!string.IsNullOrWhiteSpace(request.SortLabel))
        {
            query = request.SortLabel switch
            {
                "MovementNumber" => request.SortDirection == "Descending" ? query.OrderByDescending(m => m.MovementNumber) : query.OrderBy(m => m.MovementNumber),
                "MovementDate" => request.SortDirection == "Descending" ? query.OrderByDescending(m => m.MovementDate) : query.OrderBy(m => m.MovementDate),
                "WarehouseName" => request.SortDirection == "Descending" ? query.OrderByDescending(m => m.Warehouse.NameAr) : query.OrderBy(m => m.Warehouse.NameAr),
                "DestinationWarehouseName" => request.SortDirection == "Descending" ? query.OrderByDescending(m => m.DestinationWarehouse != null ? m.DestinationWarehouse.NameAr : "") : query.OrderBy(m => m.DestinationWarehouse != null ? m.DestinationWarehouse.NameAr : ""),
                "Status" => request.SortDirection == "Descending" ? query.OrderByDescending(m => m.Status) : query.OrderBy(m => m.Status),
                _ => request.SortDirection == "Descending" ? query.OrderByDescending(m => m.MovementDate) : query.OrderBy(m => m.MovementDate)
            };
        }
        else
        {
            query = query.OrderByDescending(m => m.MovementDate).ThenByDescending(m => m.Id);
        }

        var itemsQuery = query;
        if (request.PageSize > 0)
        {
            itemsQuery = itemsQuery.Skip(request.PageNumber * request.PageSize).Take(request.PageSize);
        }

        var items = await itemsQuery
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
                CostCenterId = m.CostCenterId,
                CostCenterName = m.CostCenter != null ? m.CostCenter.NameAr : null,
                ApprovedAt = m.ApprovedAt,
                ApprovedBy = m.ApprovedBy,
                RejectedAt = m.RejectedAt,
                RejectedBy = m.RejectedBy,
                RejectionReason = m.RejectionReason,
                TotalQuantity = m.Lines.Sum(l => (decimal?)l.Quantity) ?? 0m,
                TotalCost = m.Lines.Sum(l => (decimal?)l.TotalCost) ?? 0m,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<InventoryMovementDto>(items, totalItems, request.PageNumber, request.PageSize);
    }
}
