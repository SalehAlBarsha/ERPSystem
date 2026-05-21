using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Positions.Queries;

public class GetPositionsQuery : IRequest<List<Position>>
{
}

public class GetPositionsQueryHandler : IRequestHandler<GetPositionsQuery, List<Position>>
{
    private readonly IERPDbContext _context;

    public GetPositionsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<Position>> Handle(GetPositionsQuery request, CancellationToken cancellationToken)
    {
        return await _context.Positions
            .Include(p => p.Department)
            .ToListAsync(cancellationToken);
    }
}
