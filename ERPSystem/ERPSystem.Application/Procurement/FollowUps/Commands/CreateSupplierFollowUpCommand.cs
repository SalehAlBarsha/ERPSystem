using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.FollowUps.Commands;

public class CreateSupplierFollowUpCommand : IRequest<int>
{
    public int VendorId { get; set; }
    public int? PurchaseOrderId { get; set; }
    public DateTime FollowUpDate { get; set; }
    public string? Notes { get; set; }
}

public class CreateSupplierFollowUpCommandHandler : IRequestHandler<CreateSupplierFollowUpCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateSupplierFollowUpCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateSupplierFollowUpCommand request, CancellationToken cancellationToken)
    {
        var fup = new SupplierFollowUp
        {
            VendorId = request.VendorId,
            PurchaseOrderId = request.PurchaseOrderId,
            FollowUpDate = request.FollowUpDate,
            Notes = request.Notes
        };

        _context.SupplierFollowUps.Add(fup);
        await _context.SaveChangesAsync(cancellationToken);

        return fup.Id;
    }
}
