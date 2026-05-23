using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Identity.Auth.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Text;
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
    private readonly IConfiguration _configuration;

    public LoginCommandHandler(IERPDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<LoginResponseDto?> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers
            .Include(u => u.Roles)
            .ThenInclude(r => r.Permissions)
            .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.Username == request.Username, cancellationToken);

        if (user == null || !user.IsActive)
            return null;

        bool isPasswordValid = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
        if (!isPasswordValid)
            return null;

        bool isAdmin = user.Roles.Any(r => r.IsSystem && (r.NameEn == "System Admin" || r.NameAr == "مدير النظام" || r.NameEn == "Admin"));
        List<string> permissions;

        if (isAdmin)
        {
            // Admin gets all permissions in the system automatically
            permissions = await _context.Permissions.Select(p => p.Code).ToListAsync(cancellationToken);
        }
        else
        {
            permissions = user.Roles
                .SelectMany(r => r.Permissions)
                .Select(rp => rp.Permission.Code)
                .Distinct()
                .ToList();
        }
        
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.ASCII.GetBytes(_configuration["Jwt:Key"] ?? "default_very_long_secret_key_for_erp_system_123");
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username)
        };

        foreach (var role in user.Roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role.NameEn ?? role.NameAr));
        }

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddDays(7),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature),
            Issuer = _configuration["Jwt:Issuer"],
            Audience = _configuration["Jwt:Audience"]
        };
        
        // Add permissions as custom claims
        foreach (var p in permissions)
        {
            tokenDescriptor.Subject.AddClaim(new Claim("Permission", p));
        }

        var token = tokenHandler.CreateToken(tokenDescriptor);

        user.LastLoginAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return new LoginResponseDto
        {
            Token = tokenHandler.WriteToken(token),
            ExpiresAt = tokenDescriptor.Expires.Value,
            User = new UserInfoDto
            {
                Id = user.Id,
                Username = user.Username,
                FullName = user.FullNameAr,
                RoleName = string.Join(", ", user.Roles.Select(r => r.NameAr)),
                Permissions = permissions
            }
        };
    }
}
