using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Identity.Common;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Users.Commands;

public class CreateUserCommand : IRequest<int>
{
    public string Username { get; set; } = string.Empty;
    public string FullNameAr { get; set; } = string.Empty;
    public string? FullNameEn { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class CreateUserCommandHandler : IRequestHandler<CreateUserCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateUserCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        // 1. Validate if Username already exists
        if (await _context.AppUsers.AnyAsync(u => u.Username == request.Username, cancellationToken))
            throw new global::System.Exception("اسم المستخدم مستخدم بالفعل.");

        // 2. Validate if Email already exists (if provided)
        if (!string.IsNullOrWhiteSpace(request.Email) && 
            await _context.AppUsers.AnyAsync(u => u.Email == request.Email, cancellationToken))
            throw new global::System.Exception("البريد الإلكتروني مستخدم بالفعل.");

        // 3. Validate password complexity based on setting
        await PasswordPolicyHelper.ValidatePasswordAsync(_context, request.Password, cancellationToken);

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        var user = new AppUser
        {
            Username = request.Username,
            FullNameAr = request.FullNameAr,
            FullNameEn = request.FullNameEn,
            Email = request.Email,
            PasswordHash = passwordHash,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _context.AppUsers.Add(user);
        await _context.SaveChangesAsync(cancellationToken);

        return user.Id;
    }
}
