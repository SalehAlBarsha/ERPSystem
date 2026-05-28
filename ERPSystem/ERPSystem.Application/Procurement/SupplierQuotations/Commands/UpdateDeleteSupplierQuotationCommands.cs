using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.SupplierQuotations.Commands;

public class UpdateSupplierQuotationCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string QuotationNumber { get; set; } = string.Empty;
    public DateTime QuotationDate { get; set; }
    public DateTime ValidUntil { get; set; }
    public int VendorId { get; set; }
    public int? PurchaseRequestId { get; set; }
    public string? Notes { get; set; }

    public List<UpdateSupplierQuotationLineCommand> Lines { get; set; } = new();
}

public class UpdateSupplierQuotationLineCommand
{
    public int ItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class UpdateSupplierQuotationCommandHandler : IRequestHandler<UpdateSupplierQuotationCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateSupplierQuotationCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateSupplierQuotationCommand request, CancellationToken cancellationToken)
    {
        var sq = await _context.SupplierQuotations
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw new Exception("عرض السعر غير موجود.");

        if (sq.Status != SupplierQuotationStatus.Draft)
            throw new Exception("لا يمكن تعديل عرض السعر إلا إذا كان في حالة مسودة.");

        sq.QuotationNumber = request.QuotationNumber;
        sq.QuotationDate = request.QuotationDate;
        sq.ValidUntil = request.ValidUntil;
        sq.VendorId = request.VendorId;
        sq.PurchaseRequestId = request.PurchaseRequestId;
        sq.Notes = request.Notes;
        sq.UpdatedAt = DateTime.UtcNow;

        _context.SupplierQuotationLines.RemoveRange(sq.Lines);

        sq.Lines = request.Lines.Select(l => new SupplierQuotationLine
        {
            ItemId = l.ItemId,
            Quantity = l.Quantity,
            UnitPrice = l.UnitPrice
        }).ToList();
        
        sq.TotalAmount = sq.Lines.Sum(l => l.Quantity * l.UnitPrice);

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteSupplierQuotationCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteSupplierQuotationCommandHandler : IRequestHandler<DeleteSupplierQuotationCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteSupplierQuotationCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteSupplierQuotationCommand request, CancellationToken cancellationToken)
    {
        var sq = await _context.SupplierQuotations
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw new Exception("عرض السعر غير موجود.");

        if (sq.Status != SupplierQuotationStatus.Draft)
            throw new Exception("لا يمكن حذف عرض السعر إلا إذا كان في حالة مسودة.");

        _context.SupplierQuotationLines.RemoveRange(sq.Lines);
        _context.SupplierQuotations.Remove(sq);
        
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class UpdateSupplierQuotationStatusCommand : IRequest<bool>
{
    public int Id { get; set; }
    public SupplierQuotationStatus NewStatus { get; set; }
}

public class UpdateSupplierQuotationStatusCommandHandler : IRequestHandler<UpdateSupplierQuotationStatusCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateSupplierQuotationStatusCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateSupplierQuotationStatusCommand request, CancellationToken cancellationToken)
    {
        var sq = await _context.SupplierQuotations
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw new Exception("عرض السعر غير موجود.");
        
        sq.Status = request.NewStatus;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
