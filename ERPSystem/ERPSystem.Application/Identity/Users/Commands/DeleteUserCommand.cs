using ERPSystem.Application.Common.Interfaces;
using MediatR;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Users.Commands;

public class DeleteUserCommand : IRequest<bool>
{
    public int Id { get; set; }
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
        var user = await _context.AppUsers.FindAsync(new object[] { request.Id }, cancellationToken);
        if (user == null)
            return false;

        _context.AppUsers.Remove(user);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
