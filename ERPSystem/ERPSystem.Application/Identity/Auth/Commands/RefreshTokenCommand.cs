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
    public string Token { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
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
        if (string.IsNullOrWhiteSpace(request.Token))
            return null;

        var dbRefreshToken = await _context.UserRefreshTokens
            .Include(rt => rt.AppUser)
            .ThenInclude(u => u.Roles)
            .ThenInclude(r => r.Permissions)
            .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(rt => rt.Token == request.Token && !rt.IsRevoked, cancellationToken);

        if (dbRefreshToken == null)
            return null;

        // Check if expired
        if (dbRefreshToken.ExpiryDate <= DateTime.UtcNow)
        {
            dbRefreshToken.IsRevoked = true;
            await _context.SaveChangesAsync(cancellationToken);
            return null;
        }

        var user = dbRefreshToken.AppUser;
        if (user == null || !user.IsActive)
            return null;

        // Check if locked out
        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow)
            return null;

        // Revoke the old token (Rotation)
        dbRefreshToken.IsRevoked = true;

        // Generate a new token pair
        var response = await _jwtTokenService.GenerateTokenAsync(user, request.IpAddress, cancellationToken);
        
        await _context.SaveChangesAsync(cancellationToken);

        return response;
    }
}
