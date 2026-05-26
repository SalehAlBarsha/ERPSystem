using ERPSystem.Application.Common.Interfaces;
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
        var setting = await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "RequirePasswordComplexity", cancellationToken);
        bool requireComplexity = setting?.Value == "true";

        if (requireComplexity)
        {
            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
                throw new global::System.Exception("يجب أن تكون كلمة المرور مكونة من 8 خانات على الأقل.");

            bool hasUpper = request.Password.Any(char.IsUpper);
            bool hasLower = request.Password.Any(char.IsLower);
            bool hasDigit = request.Password.Any(char.IsDigit);
            bool hasSpecial = request.Password.Any(c => !char.IsLetterOrDigit(c));

            if (!hasUpper || !hasLower || !hasDigit || !hasSpecial)
                throw new global::System.Exception("يجب أن تحتوي كلمة المرور على حرف كبير، حرف صغير، رقم، ورمز خاص واحد على الأقل.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
                throw new global::System.Exception("يجب أن تكون كلمة المرور مكونة من 6 خانات على الأقل.");
        }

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
