using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Positions.Commands;

public class UpdatePositionCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string TitleAr { get; set; } = string.Empty;
    public string? TitleEn { get; set; }
    public int? DepartmentId { get; set; }
}

public class UpdatePositionCommandHandler : IRequestHandler<UpdatePositionCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdatePositionCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdatePositionCommand request, CancellationToken cancellationToken)
    {
        var position = await _context.Positions.FindAsync(new object[] { request.Id }, cancellationToken);
        if (position == null)
            return false;

        var exists = await _context.Positions.AnyAsync(p => p.Code == request.Code && p.Id != request.Id, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("رمز الوظيفة مكرر وموجود مسبقاً.");
        }

        position.Code = request.Code;
        position.TitleAr = request.TitleAr;
        position.TitleEn = request.TitleEn;
        position.DepartmentId = request.DepartmentId;
        position.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
