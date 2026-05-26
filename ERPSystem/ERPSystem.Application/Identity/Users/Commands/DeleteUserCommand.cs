using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Users.Commands;

public class DeleteUserCommand : IRequest<bool>
{
    public int Id { get; set; }
    public int? CurrentUserId { get; set; } // ID of the user performing the deletion
}

public class DeleteUserCommandHandler : IRequestHandler<DeleteUserCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteUserCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        // Prevent user from deleting themselves
        if (request.CurrentUserId.HasValue && request.CurrentUserId.Value == request.Id)
            return false;

        var user = await _context.AppUsers
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        if (user == null)
            return false;

        // Prevent deleting the last system admin
        bool isSystemAdmin = user.Roles.Any(r => r.IsSystem);
        if (isSystemAdmin)
        {
            var otherAdminCount = await _context.AppUsers
                .Where(u => u.Id != request.Id && u.Roles.Any(r => r.IsSystem))
                .CountAsync(cancellationToken);

            if (otherAdminCount == 0)
                return false; // Cannot delete the last system admin
        }

        _context.AppUsers.Remove(user);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
