using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Positions.Queries;

public class GetPositionByIdQuery : IRequest<Position?>
{
    public int Id { get; set; }
}

public class GetPositionByIdQueryHandler : IRequestHandler<GetPositionByIdQuery, Position?>
{
    private readonly IERPDbContext _context;

    public GetPositionByIdQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<Position?> Handle(GetPositionByIdQuery request, CancellationToken cancellationToken)
    {
        return await _context.Positions
            .Include(p => p.Department)
            .Include(p => p.Employees)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
    }
}
