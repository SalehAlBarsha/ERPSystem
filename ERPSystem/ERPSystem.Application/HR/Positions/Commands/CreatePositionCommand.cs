using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Positions.Commands;

public class CreatePositionCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string TitleAr { get; set; } = string.Empty;
    public string? TitleEn { get; set; }
    public int? DepartmentId { get; set; }
}

public class CreatePositionCommandHandler : IRequestHandler<CreatePositionCommand, int>
{
    private readonly IERPDbContext _context;

    public CreatePositionCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreatePositionCommand request, CancellationToken cancellationToken)
    {
        var exists = await _context.Positions.AnyAsync(p => p.Code == request.Code, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("رمز الوظيفة مكرر وموجود مسبقاً.");
        }

        var position = new Position
        {
            Code = request.Code,
            TitleAr = request.TitleAr,
            TitleEn = request.TitleEn,
            DepartmentId = request.DepartmentId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Positions.Add(position);
        await _context.SaveChangesAsync(cancellationToken);

        return position.Id;
    }
}
