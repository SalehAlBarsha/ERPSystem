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
    public string IpAddress { get; set; } = string.Empty;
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

        // Check if account is locked
        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow)
        {
            await LogFailedAttempt(request.Username, $"Account locked until {user.LockoutEnd.Value}", cancellationToken);
            throw new global::System.Exception("تم قفل هذا الحساب مؤقتاً بسبب محاولات دخول خاطئة متكررة. يرجى المحاولة لاحقاً.");
        }

        bool isPasswordValid = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
        if (!isPasswordValid)
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= 5)
            {
                user.LockoutEnd = DateTime.UtcNow.AddMinutes(15);
                await LogFailedAttempt(request.Username, "Account locked out due to 5 failed attempts", cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
                throw new global::System.Exception("تم قفل هذا الحساب مؤقتاً بسبب محاولات دخول خاطئة متكررة. يرجى المحاولة لاحقاً.");
            }
            else
            {
                await LogFailedAttempt(request.Username, $"Invalid password. Attempt {user.FailedLoginAttempts} of 5", cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
                return null;
            }
        }

        // Reset failed login attempts on success
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = DateTime.UtcNow;

        var response = await _jwtTokenService.GenerateTokenAsync(user, request.IpAddress, cancellationToken);
        if (response != null)
        {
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
