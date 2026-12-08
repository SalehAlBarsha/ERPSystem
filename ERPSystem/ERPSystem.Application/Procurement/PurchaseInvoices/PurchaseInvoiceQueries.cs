using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Common.Models;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.PurchaseInvoices;

public class GetPurchaseInvoicesQuery : IRequest<PagedResult<PurchaseInvoiceDto>>
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int? VendorId { get; set; }
    public PurchaseInvoiceStatus? Status { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 15;
}

public class GetPurchaseInvoicesQueryHandler : IRequestHandler<GetPurchaseInvoicesQuery, PagedResult<PurchaseInvoiceDto>>
{
    private readonly IERPDbContext _context;

    public GetPurchaseInvoicesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<PurchaseInvoiceDto>> Handle(GetPurchaseInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PurchaseInvoices
            .AsNoTracking()
            .Include(i => i.Vendor)
            .Include(i => i.Branch)
            .Include(i => i.Warehouse)
            .Include(i => i.Currency)
            .Include(i => i.CostCenter)
            .Include(i => i.JournalEntry)
            .AsQueryable();

        if (request.FromDate.HasValue)
            query = query.Where(i => i.InvoiceDate >= request.FromDate.Value.Date);
        if (request.ToDate.HasValue)
            query = query.Where(i => i.InvoiceDate < request.ToDate.Value.Date.AddDays(1));
        if (request.VendorId.HasValue)
            query = query.Where(i => i.VendorId == request.VendorId.Value);
        if (request.Status.HasValue)
            query = query.Where(i => i.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = request.Search.Trim();
            query = query.Where(i =>
                i.InvoiceNumber.Contains(s) ||
                (i.VendorInvoiceNumber != null && i.VendorInvoiceNumber.Contains(s)) ||
                i.Vendor.NameAr.Contains(s));
        }

        int total = await query.CountAsync(cancellationToken);

        var itemsQuery = query
            .OrderByDescending(i => i.InvoiceDate)
            .ThenByDescending(i => i.Id);

        var paged = request.PageSize > 0
            ? itemsQuery.Skip(request.PageNumber * request.PageSize).Take(request.PageSize)
            : itemsQuery;

        var rows = await paged.Select(i => new PurchaseInvoiceDto
        {
            Id = i.Id,
            InvoiceNumber = i.InvoiceNumber,
            VendorInvoiceNumber = i.VendorInvoiceNumber,
            InvoiceType = i.InvoiceType,
            Status = i.Status,
            InvoiceDate = i.InvoiceDate,
            DueDate = i.DueDate,
            VendorId = i.VendorId,
            VendorCode = i.Vendor.Code,
            VendorName = i.Vendor.NameAr,
            BranchId = i.BranchId,
            BranchName = i.Branch.NameAr,
            WarehouseId = i.WarehouseId,
            WarehouseName = i.Warehouse.NameAr,
            PurchaseOrderId = i.PurchaseOrderId,
            GoodsReceiptId = i.GoodsReceiptId,
            CostCenterId = i.CostCenterId,
            CostCenterName = i.CostCenter != null ? i.CostCenter.NameAr : null,
            CurrencyId = i.CurrencyId,
            CurrencyCode = i.Currency != null ? i.Currency.Code : string.Empty,
            ExchangeRate = i.ExchangeRate,
            SubTotal = i.SubTotal,
            DiscountAmount = i.DiscountAmount,
            TaxAmount = i.TaxAmount,
            TotalAmount = i.TotalAmount,
            PaidAmount = i.PaidAmount,
            RemainingAmount = i.RemainingAmount,
            JournalEntryId = i.JournalEntryId,
            JournalEntryNumber = i.JournalEntry != null ? i.JournalEntry.EntryNumber : null,
            InventoryMovementId = i.InventoryMovementId,
            OriginalInvoiceId = i.OriginalInvoiceId,
            Notes = i.Notes
        }).ToListAsync(cancellationToken);

        return new PagedResult<PurchaseInvoiceDto>(rows, total, request.PageNumber, request.PageSize);
    }
}

public class GetPurchaseInvoiceByIdQuery : IRequest<PurchaseInvoiceDto>
{
    public int Id { get; set; }
}

public class GetPurchaseInvoiceByIdQueryHandler : IRequestHandler<GetPurchaseInvoiceByIdQuery, PurchaseInvoiceDto>
{
    private readonly IERPDbContext _context;

    public GetPurchaseInvoiceByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PurchaseInvoiceDto> Handle(GetPurchaseInvoiceByIdQuery request, CancellationToken cancellationToken)
    {
        var inv = await _context.PurchaseInvoices
            .AsNoTracking()
            .Include(i => i.Vendor)
            .Include(i => i.Branch)
            .Include(i => i.Warehouse)
            .Include(i => i.Currency)
            .Include(i => i.CostCenter)
            .Include(i => i.JournalEntry)
            .Include(i => i.Lines).ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new KeyNotFoundException("فاتورة المشتريات غير موجودة.");

        return new PurchaseInvoiceDto
        {
            Id = inv.Id,
            InvoiceNumber = inv.InvoiceNumber,
            VendorInvoiceNumber = inv.VendorInvoiceNumber,
            InvoiceType = inv.InvoiceType,
            Status = inv.Status,
            InvoiceDate = inv.InvoiceDate,
            DueDate = inv.DueDate,
            VendorId = inv.VendorId,
            VendorCode = inv.Vendor.Code,
            VendorName = inv.Vendor.NameAr,
            BranchId = inv.BranchId,
            BranchName = inv.Branch.NameAr,
            WarehouseId = inv.WarehouseId,
            WarehouseName = inv.Warehouse.NameAr,
            PurchaseOrderId = inv.PurchaseOrderId,
            GoodsReceiptId = inv.GoodsReceiptId,
            CostCenterId = inv.CostCenterId,
            CostCenterName = inv.CostCenter?.NameAr,
            CurrencyId = inv.CurrencyId,
            CurrencyCode = inv.Currency?.Code ?? string.Empty,
            ExchangeRate = inv.ExchangeRate,
            SubTotal = inv.SubTotal,
            DiscountAmount = inv.DiscountAmount,
            TaxAmount = inv.TaxAmount,
            TotalAmount = inv.TotalAmount,
            PaidAmount = inv.PaidAmount,
            RemainingAmount = inv.RemainingAmount,
            JournalEntryId = inv.JournalEntryId,
            JournalEntryNumber = inv.JournalEntry?.EntryNumber,
            InventoryMovementId = inv.InventoryMovementId,
            OriginalInvoiceId = inv.OriginalInvoiceId,
            Notes = inv.Notes,
            Lines = inv.Lines.OrderBy(l => l.LineOrder).Select(l => new PurchaseInvoiceLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item?.ItemCode,
                ItemNameAr = l.Item?.NameAr,
                Description = l.Description,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountAmount = l.DiscountAmount,
                TaxPercentage = l.TaxPercentage,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal,
                LineOrder = l.LineOrder
            }).ToList()
        };
    }
}
