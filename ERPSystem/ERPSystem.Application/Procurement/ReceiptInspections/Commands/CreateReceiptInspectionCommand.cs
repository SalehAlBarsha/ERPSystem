using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.ReceiptInspections.Commands;

public class CreateReceiptInspectionCommand : IRequest<int>
{
    public DateTime InspectionDate { get; set; }
    public int GoodsReceiptId { get; set; }
    public int? InspectorEmployeeId { get; set; }
    public ReceiptInspectionStatus OverallResult { get; set; }
    public string? Notes { get; set; }

    public List<CreateReceiptInspectionLineCommand> Lines { get; set; } = new();
}

public class CreateReceiptInspectionLineCommand
{
    public int ItemId { get; set; }
    public decimal InspectedQuantity { get; set; }
    public decimal AcceptedQuantity { get; set; }
    public string? RejectionReason { get; set; }
}

public class CreateReceiptInspectionCommandHandler : IRequestHandler<CreateReceiptInspectionCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateReceiptInspectionCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateReceiptInspectionCommand request, CancellationToken cancellationToken)
    {
        var settings = await _context.ProcurementSettings.FirstOrDefaultAsync(cancellationToken);
        string prefix = settings?.ReceiptInspectionPrefix ?? "RI-";
        
        var count = await _context.ReceiptInspections.CountAsync(cancellationToken);
        string newNumber = $"{prefix}{DateTime.Now:yyyyMMdd}-{(count + 1):D4}";

        var ri = new ReceiptInspection
        {
            InspectionNumber = newNumber,
            InspectionDate = request.InspectionDate,
            GoodsReceiptId = request.GoodsReceiptId,
            InspectorEmployeeId = request.InspectorEmployeeId,
            Status = request.OverallResult,
            Notes = request.Notes,
            Lines = request.Lines.Select(l => new ReceiptInspectionLine
            {
                ItemId = l.ItemId,
                InspectedQuantity = l.InspectedQuantity,
                AcceptedQuantity = l.AcceptedQuantity,
                RejectionReason = l.RejectionReason
            }).ToList()
        };

        _context.ReceiptInspections.Add(ri);
        await _context.SaveChangesAsync(cancellationToken);

        return ri.Id;
    }
}
