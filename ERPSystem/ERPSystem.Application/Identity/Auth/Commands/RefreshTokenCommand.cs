using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Identity.Auth.DTOs;
using ERPSystem.Application.Identity.Auth.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Auth.Commands;

public class RefreshTokenCommand : IRequest<LoginResponseDto?>
{
    public int UserId { get; set; }
}

public class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, LoginResponseDto?>
{
    private readonly IERPDbContext _context;
    private readonly IJwtTokenService _jwtTokenService;

    public RefreshTokenCommandHandler(IERPDbContext context, IJwtTokenService jwtTokenService)
    {
        _context = context;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<LoginResponseDto?> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers
            .Include(u => u.Roles)
            .ThenInclude(r => r.Permissions)
            .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user == null || !user.IsActive)
            return null;

        return await _jwtTokenService.GenerateTokenAsync(user, cancellationToken);
    }
}
