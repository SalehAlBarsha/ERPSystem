using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Domain.Sales.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Queries;

public class OpenInvoiceForAllocationDto
{
    public int? SalesInvoiceId { get; set; }
    public int? PurchaseInvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
}

public class GetOpenInvoicesForPartyQuery : IRequest<List<OpenInvoiceForAllocationDto>>
{
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
}

public class GetOpenInvoicesForPartyQueryHandler : IRequestHandler<GetOpenInvoicesForPartyQuery, List<OpenInvoiceForAllocationDto>>
{
    private readonly IERPDbContext _context;

    public GetOpenInvoicesForPartyQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<OpenInvoiceForAllocationDto>> Handle(GetOpenInvoicesForPartyQuery request, CancellationToken cancellationToken)
    {
        if (request.CustomerId.HasValue)
        {
            return await _context.SalesInvoices
                .AsNoTracking()
                .Where(s => s.CustomerId == request.CustomerId.Value
                         && s.Status != SalesInvoiceStatus.Draft
                         && s.Status != SalesInvoiceStatus.Cancelled
                         && s.InvoiceType != SalesInvoiceType.Return
                         && s.RemainingAmount > 0)
                .OrderBy(s => s.InvoiceDate)
                .Select(s => new OpenInvoiceForAllocationDto
                {
                    SalesInvoiceId = s.Id,
                    InvoiceNumber = s.InvoiceNumber,
                    InvoiceDate = s.InvoiceDate,
                    TotalAmount = s.TotalAmount,
                    PaidAmount = s.PaidAmount,
                    RemainingAmount = s.RemainingAmount
                })
                .ToListAsync(cancellationToken);
        }

        if (request.VendorId.HasValue)
        {
            return await _context.PurchaseInvoices
                .AsNoTracking()
                .Where(p => p.VendorId == request.VendorId.Value
                         && p.Status == PurchaseInvoiceStatus.Posted
                         && p.InvoiceType != PurchaseInvoiceType.Return
                         && p.RemainingAmount > 0)
                .OrderBy(p => p.InvoiceDate)
                .Select(p => new OpenInvoiceForAllocationDto
                {
                    PurchaseInvoiceId = p.Id,
                    InvoiceNumber = p.InvoiceNumber,
                    InvoiceDate = p.InvoiceDate,
                    TotalAmount = p.TotalAmount,
                    PaidAmount = p.PaidAmount,
                    RemainingAmount = p.RemainingAmount
                })
                .ToListAsync(cancellationToken);
        }

        return new List<OpenInvoiceForAllocationDto>();
    }
}
