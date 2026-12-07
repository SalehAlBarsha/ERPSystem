using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Identity.Common;
using MediatR;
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
        await PasswordPolicyHelper.ValidatePasswordAsync(_context, request.NewPassword, cancellationToken);

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
