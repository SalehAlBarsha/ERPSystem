using ERPSystem.Application.Common.Interfaces;
using MediatR;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Roles.Commands;

public class DeleteRoleCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteRoleCommandHandler : IRequestHandler<DeleteRoleCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteRoleCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await _context.AppRoles.FindAsync(new object[] { request.Id }, cancellationToken);
        
        if (role == null || role.IsSystem)
            return false;

        _context.AppRoles.Remove(role);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
