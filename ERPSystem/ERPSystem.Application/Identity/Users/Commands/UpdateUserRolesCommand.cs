using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Users.Commands;

public class UpdateUserRolesCommand : IRequest<bool>
{
    public int UserId { get; set; }
    public List<int> RoleIds { get; set; } = new();
}

public class UpdateUserRolesCommandHandler : IRequestHandler<UpdateUserRolesCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateUserRolesCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateUserRolesCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
            
        if (user == null)
            return false;

        var newRoles = await _context.AppRoles
            .Where(r => request.RoleIds.Contains(r.Id))
            .ToListAsync(cancellationToken);

        // Update the many-to-many relationship
        user.Roles.Clear();
        foreach (var role in newRoles)
        {
            user.Roles.Add(role);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
