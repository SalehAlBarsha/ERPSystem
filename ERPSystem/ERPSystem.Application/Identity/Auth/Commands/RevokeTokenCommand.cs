using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Auth.Commands;

public class RevokeTokenCommand : IRequest<bool>
{
    public string Token { get; set; } = string.Empty;
}

public class RevokeTokenCommandHandler : IRequestHandler<RevokeTokenCommand, bool>
{
    private readonly IERPDbContext _context;

    public RevokeTokenCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(RevokeTokenCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
            return false;

        var dbRefreshToken = await _context.UserRefreshTokens
            .FirstOrDefaultAsync(rt => rt.Token == request.Token, cancellationToken);

        if (dbRefreshToken == null)
            return false;

        dbRefreshToken.IsRevoked = true;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
