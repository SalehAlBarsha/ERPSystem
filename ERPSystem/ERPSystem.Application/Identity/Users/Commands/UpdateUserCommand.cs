using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Users.Commands;

public class UpdateUserCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullNameAr { get; set; } = string.Empty;
    public string? FullNameEn { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Password { get; set; }
    public bool IsActive { get; set; }
    public int RoleId { get; set; }
}

public class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateUserCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers.FindAsync(new object[] { request.Id }, cancellationToken);
        if (user == null)
            return false;

        user.Username = request.Username;
        user.FullNameAr = request.FullNameAr;
        user.FullNameEn = request.FullNameEn;
        user.Email = request.Email;
        user.IsActive = request.IsActive;
        user.RoleId = request.RoleId;
        user.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrEmpty(request.Password))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
