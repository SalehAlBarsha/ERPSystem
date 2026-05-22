using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Users.Queries;

public class GetUsersPagedQuery : IRequest<UsersPagedResultDto>
{
    public string? SearchString { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class UsersPagedResultDto
{
    public List<AppUser> Items { get; set; } = new();
    public int TotalCount { get; set; }
}

public class GetUsersPagedQueryHandler : IRequestHandler<GetUsersPagedQuery, UsersPagedResultDto>
{
    private readonly IERPDbContext _context;

    public GetUsersPagedQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<UsersPagedResultDto> Handle(GetUsersPagedQuery request, CancellationToken cancellationToken)
    {
        var query = _context.AppUsers.Include(u => u.Roles).AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.SearchString))
        {
            var search = request.SearchString.ToLower();
            query = query.Where(u => u.Username.ToLower().Contains(search) || 
                                     u.FullNameAr.ToLower().Contains(search) ||
                                     u.Email.ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(u => u.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new UsersPagedResultDto
        {
            Items = items,
            TotalCount = totalCount
        };
    }
}
