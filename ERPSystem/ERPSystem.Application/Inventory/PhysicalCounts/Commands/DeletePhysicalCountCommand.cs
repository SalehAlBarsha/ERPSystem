using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.PhysicalCounts.Commands;

public class DeletePhysicalCountCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeletePhysicalCountCommandHandler : IRequestHandler<DeletePhysicalCountCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeletePhysicalCountCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeletePhysicalCountCommand request, CancellationToken cancellationToken)
    {
        var count = await _context.PhysicalCounts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (count == null)
            throw new Exception("جلسة الجرد غير موجودة.");

        if (count.Status == PhysicalCountStatus.Approved)
            throw new Exception("لا يمكن حذف جلسة جرد تم اعتمادها وترحيل تسوياتها المخزنية والمحاسبية.");

        _context.PhysicalCountLines.RemoveRange(count.Lines);
        _context.PhysicalCounts.Remove(count);

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class CancelPhysicalCountCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string? Reason { get; set; }
}

public class CancelPhysicalCountCommandHandler : IRequestHandler<CancelPhysicalCountCommand, bool>
{
    private readonly IERPDbContext _context;

    public CancelPhysicalCountCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(CancelPhysicalCountCommand request, CancellationToken cancellationToken)
    {
        var count = await _context.PhysicalCounts
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (count == null)
            throw new Exception("جلسة الجرد غير موجودة.");

        if (count.Status == PhysicalCountStatus.Approved)
            throw new Exception("لا يمكن إلغاء جلسة جرد تم اعتمادها مسبقاً.");

        count.Status = PhysicalCountStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(request.Reason))
        {
            count.Notes = string.IsNullOrWhiteSpace(count.Notes) 
                ? $"سبب الإلغاء: {request.Reason}" 
                : $"{count.Notes} | سبب الإلغاء: {request.Reason}";
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
