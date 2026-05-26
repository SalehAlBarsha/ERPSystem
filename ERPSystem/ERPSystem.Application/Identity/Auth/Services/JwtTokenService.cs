using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Identity.Auth.DTOs;
using ERPSystem.Domain.Identity.Entities;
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

namespace ERPSystem.Application.Identity.Auth.Services;

public interface IJwtTokenService
{
    Task<LoginResponseDto?> GenerateTokenAsync(AppUser user, string ipAddress = "", CancellationToken cancellationToken = default);
}

public class JwtTokenService : IJwtTokenService
{
    private readonly IERPDbContext _context;
    private readonly IConfiguration _configuration;

    public JwtTokenService(IERPDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<LoginResponseDto?> GenerateTokenAsync(AppUser user, string ipAddress = "", CancellationToken cancellationToken = default)
    {
        if (user == null || !user.IsActive)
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

        // Add FullNameAr to claims for UI display
        claims.Add(new Claim("FullNameAr", user.FullNameAr));

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            // Phase 4: Reduce JWT Token expiration to 1 hour (was 7 days)
            Expires = DateTime.UtcNow.AddHours(1),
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

        // Generate and save Refresh Token
        var refreshTokenStr = GenerateRandomToken();
        var refreshToken = new UserRefreshToken
        {
            AppUserId = user.Id,
            Token = refreshTokenStr,
            ExpiryDate = DateTime.UtcNow.AddDays(7), // Valid for 7 days
            IsRevoked = false,
            CreatedByIp = ipAddress,
            CreatedAt = DateTime.UtcNow
        };

        _context.UserRefreshTokens.Add(refreshToken);
        await _context.SaveChangesAsync(cancellationToken);

        return new LoginResponseDto
        {
            Token = tokenHandler.WriteToken(token),
            RefreshToken = refreshTokenStr,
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

    private string GenerateRandomToken()
    {
        var randomNumber = new byte[64];
        using var rng = global::System.Security.Cryptography.RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);
        return Convert.ToBase64String(randomNumber);
    }
}
