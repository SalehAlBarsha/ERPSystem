using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.SupplierQuotations.Commands;

public class CreateSupplierQuotationCommand : IRequest<int>
{
    public string QuotationNumber { get; set; } = string.Empty;
    public DateTime QuotationDate { get; set; }
    public DateTime ValidUntil { get; set; }
    public int VendorId { get; set; }
    public int? PurchaseRequestId { get; set; }
    public string? Notes { get; set; }

    public List<CreateSupplierQuotationLineCommand> Lines { get; set; } = new();
}

public class CreateSupplierQuotationLineCommand
{
    public int ItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class CreateSupplierQuotationCommandHandler : IRequestHandler<CreateSupplierQuotationCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateSupplierQuotationCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateSupplierQuotationCommand request, CancellationToken cancellationToken)
    {
        var sq = new SupplierQuotation
        {
            QuotationNumber = request.QuotationNumber,
            QuotationDate = request.QuotationDate,
            ValidUntil = request.ValidUntil,
            VendorId = request.VendorId,
            PurchaseRequestId = request.PurchaseRequestId,
            Notes = request.Notes,
            Status = SupplierQuotationStatus.Draft,
            TotalAmount = request.Lines.Sum(l => l.Quantity * l.UnitPrice),
            Lines = request.Lines.Select(l => new SupplierQuotationLine
            {
                ItemId = l.ItemId,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice
            }).ToList()
        };

        _context.SupplierQuotations.Add(sq);
        await _context.SaveChangesAsync(cancellationToken);

        return sq.Id;
    }
}
