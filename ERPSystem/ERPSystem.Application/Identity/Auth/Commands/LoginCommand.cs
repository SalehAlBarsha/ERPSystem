using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Identity.Auth.DTOs;
using ERPSystem.Application.Identity.Auth.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Auth.Commands;

public class LoginCommand : IRequest<LoginResponseDto?>
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class LoginCommandHandler : IRequestHandler<LoginCommand, LoginResponseDto?>
{
    private readonly IERPDbContext _context;
    private readonly IJwtTokenService _jwtTokenService;

    public LoginCommandHandler(IERPDbContext context, IJwtTokenService jwtTokenService)
    {
        _context = context;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<LoginResponseDto?> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers
            .Include(u => u.Roles)
            .ThenInclude(r => r.Permissions)
            .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.Username == request.Username, cancellationToken);

        if (user == null || !user.IsActive)
        {
            await LogFailedAttempt(request.Username, "User not found or inactive", cancellationToken);
            return null;
        }

        bool isPasswordValid = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
        if (!isPasswordValid)
        {
            await LogFailedAttempt(request.Username, "Invalid password", cancellationToken);
            return null;
        }

        var response = await _jwtTokenService.GenerateTokenAsync(user, cancellationToken);
        if (response != null)
        {
            user.LastLoginAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return response;
    }

    private async Task LogFailedAttempt(string username, string reason, CancellationToken cancellationToken)
    {
        var auditLog = new ERPSystem.Domain.Identity.Entities.AuditLog
        {
            UserName = username,
            Action = "Failed Login",
            EntityType = "Authentication",
            NewValues = reason,
            Timestamp = DateTime.UtcNow
        };
        _context.AuditLogs.Add(auditLog);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
