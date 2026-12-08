using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Users.Queries;

public class GetUsersQuery : IRequest<List<AppUser>>
{
}

public class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, List<AppUser>>
{
    private readonly IERPDbContext _context;

    public GetUsersQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<AppUser>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        return await _context.AppUsers
            .AsNoTracking()
            .Include(u => u.Roles)
            .ToListAsync(cancellationToken);
    }
}
