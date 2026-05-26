using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Users.Commands;

public class ChangePasswordCommand : IRequest<bool>
{
    public int UserId { get; set; }
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class ChangePasswordCommandHandler : IRequestHandler<ChangePasswordCommand, bool>
{
    private readonly IERPDbContext _context;

    public ChangePasswordCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers.FindAsync(new object[] { request.UserId }, cancellationToken);
        if (user == null)
            return false;

        bool isPasswordValid = BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash);
        if (!isPasswordValid)
            return false;

        // Validate password complexity based on setting
        var setting = await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "RequirePasswordComplexity", cancellationToken);
        bool requireComplexity = setting?.Value == "true";

        if (requireComplexity)
        {
            if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
                throw new global::System.Exception("يجب أن تكون كلمة المرور مكونة من 8 خانات على الأقل.");

            bool hasUpper = request.NewPassword.Any(char.IsUpper);
            bool hasLower = request.NewPassword.Any(char.IsLower);
            bool hasDigit = request.NewPassword.Any(char.IsDigit);
            bool hasSpecial = request.NewPassword.Any(c => !char.IsLetterOrDigit(c));

            if (!hasUpper || !hasLower || !hasDigit || !hasSpecial)
                throw new global::System.Exception("يجب أن تحتوي كلمة المرور على حرف كبير، حرف صغير، رقم، ورمز خاص واحد على الأقل.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
                throw new global::System.Exception("يجب أن تكون كلمة المرور مكونة من 6 خانات على الأقل.");
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
