using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.PurchaseRequests.Commands;

public class CreatePurchaseRequestCommand : IRequest<int>
{
    public DateTime RequestDate { get; set; }
    public int? DepartmentId { get; set; }
    public DateTime ExpectedDate { get; set; }
    public string? Notes { get; set; }

    public List<CreatePurchaseRequestLineCommand> Lines { get; set; } = new();
}

public class CreatePurchaseRequestLineCommand
{
    public int ItemId { get; set; }
    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    public int UnitOfMeasureId { get; set; }
}

public class CreatePurchaseRequestCommandHandler : IRequestHandler<CreatePurchaseRequestCommand, int>
{
    private readonly IERPDbContext _context;
    public CreatePurchaseRequestCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreatePurchaseRequestCommand request, CancellationToken cancellationToken)
    {
        var settings = await _context.ProcurementSettings.FirstOrDefaultAsync(cancellationToken);
        string prefix = settings?.PurchaseRequestPrefix ?? "PR-";
        
        var count = await _context.PurchaseRequests.CountAsync(cancellationToken);
        string newNumber = $"{prefix}{DateTime.Now:yyyyMMdd}-{(count + 1):D4}";

        var pr = new PurchaseRequest
        {
            RequestNumber = newNumber,
            RequestDate = request.RequestDate,
            DepartmentId = request.DepartmentId,
            ExpectedDate = request.ExpectedDate,
            Status = PurchaseRequestStatus.Draft,
            Notes = request.Notes,
            Lines = request.Lines.Select(l => new PurchaseRequestLine
            {
                ItemId = l.ItemId,
                Description = l.Description,
                Quantity = l.Quantity,
                UnitOfMeasureId = l.UnitOfMeasureId
            }).ToList()
        };

        _context.PurchaseRequests.Add(pr);
        await _context.SaveChangesAsync(cancellationToken);

        return pr.Id;
    }
}
