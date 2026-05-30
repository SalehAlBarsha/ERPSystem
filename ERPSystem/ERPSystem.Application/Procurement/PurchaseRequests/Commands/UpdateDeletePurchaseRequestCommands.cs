using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.PurchaseRequests.Commands;

public class UpdatePurchaseRequestCommand : IRequest<bool>
{
    public int Id { get; set; }
    public DateTime RequestDate { get; set; }
    public int? DepartmentId { get; set; }
    public DateTime ExpectedDate { get; set; }
    public string? Notes { get; set; }

    public List<UpdatePurchaseRequestLineCommand> Lines { get; set; } = new();
}

public class UpdatePurchaseRequestLineCommand
{
    public int ItemId { get; set; }
    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    public int UnitOfMeasureId { get; set; }
}

public class UpdatePurchaseRequestCommandHandler : IRequestHandler<UpdatePurchaseRequestCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePurchaseRequestCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePurchaseRequestCommand request, CancellationToken cancellationToken)
    {
        var pr = await _context.PurchaseRequests
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("طلب الشراء غير موجود.");

        if (pr.Status != PurchaseRequestStatus.Draft)
            throw new Exception("لا يمكن تعديل طلب الشراء إلا إذا كان في حالة مسودة.");

        pr.RequestDate = request.RequestDate;
        pr.DepartmentId = request.DepartmentId;
        pr.ExpectedDate = request.ExpectedDate;
        pr.Notes = request.Notes;
        pr.UpdatedAt = DateTime.UtcNow;

        _context.PurchaseRequestLines.RemoveRange(pr.Lines);

        pr.Lines = request.Lines.Select(l => new PurchaseRequestLine
        {
            ItemId = l.ItemId,
            Description = l.Description,
            Quantity = l.Quantity,
            UnitOfMeasureId = l.UnitOfMeasureId
        }).ToList();

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeletePurchaseRequestCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeletePurchaseRequestCommandHandler : IRequestHandler<DeletePurchaseRequestCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeletePurchaseRequestCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeletePurchaseRequestCommand request, CancellationToken cancellationToken)
    {
        var pr = await _context.PurchaseRequests
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("طلب الشراء غير موجود.");

        if (pr.Status != PurchaseRequestStatus.Draft)
            throw new Exception("لا يمكن حذف طلب الشراء إلا إذا كان في حالة مسودة.");

        _context.PurchaseRequestLines.RemoveRange(pr.Lines);
        _context.PurchaseRequests.Remove(pr);
        
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class UpdatePurchaseRequestStatusCommand : IRequest<bool>
{
    public int Id { get; set; }
    public PurchaseRequestStatus NewStatus { get; set; }
}

public class UpdatePurchaseRequestStatusCommandHandler : IRequestHandler<UpdatePurchaseRequestStatusCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePurchaseRequestStatusCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePurchaseRequestStatusCommand request, CancellationToken cancellationToken)
    {
        var pr = await _context.PurchaseRequests
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("طلب الشراء غير موجود.");

        // Here we could add authorization logic or approval chains checks
        
        pr.Status = request.NewStatus;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
