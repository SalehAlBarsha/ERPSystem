using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Roles.Queries;

public class GetRolesQuery : IRequest<List<AppRole>>
{
}

public class GetRolesQueryHandler : IRequestHandler<GetRolesQuery, List<AppRole>>
{
    private readonly IERPDbContext _context;

    public GetRolesQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<AppRole>> Handle(GetRolesQuery request, CancellationToken cancellationToken)
    {
        return await _context.AppRoles
            .AsNoTracking()
            .Include(r => r.Permissions)
            .ThenInclude(rp => rp.Permission)
            .ToListAsync(cancellationToken);
    }
}
