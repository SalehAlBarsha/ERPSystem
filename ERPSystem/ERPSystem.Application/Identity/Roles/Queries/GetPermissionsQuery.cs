using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Roles.Queries;

public class GetPermissionsQuery : IRequest<List<Permission>>
{
}

public class GetPermissionsQueryHandler : IRequestHandler<GetPermissionsQuery, List<Permission>>
{
    private readonly IERPDbContext _context;

    public GetPermissionsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<Permission>> Handle(GetPermissionsQuery request, CancellationToken cancellationToken)
    {
        return await _context.Permissions.ToListAsync(cancellationToken);
    }
}
