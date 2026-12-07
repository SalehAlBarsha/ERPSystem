using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Identity.Common;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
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

        if (string.IsNullOrWhiteSpace(request.Username))
            throw new global::System.Exception("اسم المستخدم مطلوب.");

        if (await _context.AppUsers.AnyAsync(u => u.Username == request.Username && u.Id != request.Id, cancellationToken))
            throw new global::System.Exception("اسم المستخدم مستخدم بالفعل.");

        if (!string.IsNullOrWhiteSpace(request.Email) &&
            await _context.AppUsers.AnyAsync(u => u.Email == request.Email && u.Id != request.Id, cancellationToken))
            throw new global::System.Exception("البريد الإلكتروني مستخدم بالفعل.");

        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            await PasswordPolicyHelper.ValidatePasswordAsync(_context, request.Password, cancellationToken);
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        user.Username = request.Username;
        user.FullNameAr = request.FullNameAr;
        user.FullNameEn = request.FullNameEn;
        user.Email = request.Email;
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
