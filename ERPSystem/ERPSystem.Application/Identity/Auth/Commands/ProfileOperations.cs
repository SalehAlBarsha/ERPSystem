using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.System.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Auth.Commands;

public class UserProfileDto
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullNameAr { get; set; } = string.Empty;
    public string? FullNameEn { get; set; }
    public string Email { get; set; } = string.Empty;
    public DateTime? LastLoginAt { get; set; }
    public List<string> Roles { get; set; } = new();
    public List<string> DockAppsOrder { get; set; } = new();
    public bool HasCustomDockOrder { get; set; }
}

public class GetMyProfileQuery : IRequest<UserProfileDto?>
{
    public int UserId { get; set; }
}

public class GetMyProfileQueryHandler : IRequestHandler<GetMyProfileQuery, UserProfileDto?>
{
    private readonly IERPDbContext _context;
    private const string DefaultDockOrder = "Sales,Accounting,Finance,Inventory,Procurement,Reports,Employees,Attendance,Payroll,Settings";

    public GetMyProfileQueryHandler(IERPDbContext context) => _context = context;

    public async Task<UserProfileDto?> Handle(GetMyProfileQuery request, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers
            .AsNoTracking()
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user == null) return null;

        var userDockKey = $"Dock_Apps_Order_User_{user.Id}";
        var dockSettings = await _context.SystemSettings
            .AsNoTracking()
            .Where(s => s.Key == userDockKey || s.Key == "Dock_Apps_Order")
            .ToListAsync(cancellationToken);

        var userDock = dockSettings.FirstOrDefault(s => s.Key == userDockKey);
        var globalDock = dockSettings.FirstOrDefault(s => s.Key == "Dock_Apps_Order");
        var effectiveDock = !string.IsNullOrWhiteSpace(userDock?.Value)
            ? userDock.Value
            : (globalDock?.Value ?? DefaultDockOrder);

        return new UserProfileDto
        {
            Id = user.Id,
            Username = user.Username,
            FullNameAr = user.FullNameAr,
            FullNameEn = user.FullNameEn,
            Email = user.Email,
            LastLoginAt = user.LastLoginAt,
            Roles = user.Roles.Select(r => r.NameAr).ToList(),
            DockAppsOrder = effectiveDock.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
            HasCustomDockOrder = userDock != null && !string.IsNullOrWhiteSpace(userDock.Value)
        };
    }
}

public class UpdateMyProfileCommand : IRequest<bool>
{
    public int UserId { get; set; }
    public string FullNameAr { get; set; } = string.Empty;
    public string? FullNameEn { get; set; }
    public string Email { get; set; } = string.Empty;
}

public class UpdateMyProfileCommandHandler : IRequestHandler<UpdateMyProfileCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateMyProfileCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateMyProfileCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.FullNameAr))
            throw new Exception("الاسم بالعربية مطلوب.");

        var user = await _context.AppUsers.FindAsync(new object[] { request.UserId }, cancellationToken);
        if (user == null) return false;

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var emailExists = await _context.AppUsers
                .AnyAsync(u => u.Email == request.Email.Trim() && u.Id != request.UserId, cancellationToken);
            if (emailExists)
                throw new Exception("البريد الإلكتروني مستخدم بالفعل من قبل حساب آخر.");
        }

        user.FullNameAr = request.FullNameAr.Trim();
        user.FullNameEn = request.FullNameEn?.Trim();
        user.Email = request.Email?.Trim() ?? string.Empty;
        user.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class UpdateMyDockOrderCommand : IRequest<bool>
{
    public int UserId { get; set; }
    public List<string>? DockAppsOrder { get; set; }
}

public class UpdateMyDockOrderCommandHandler : IRequestHandler<UpdateMyDockOrderCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateMyDockOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateMyDockOrderCommand request, CancellationToken cancellationToken)
    {
        var key = $"Dock_Apps_Order_User_{request.UserId}";
        var existing = await _context.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);

        // Passing null resets to system default
        if (request.DockAppsOrder == null)
        {
            if (existing != null)
            {
                _context.SystemSettings.Remove(existing);
                await _context.SaveChangesAsync(cancellationToken);
            }
            return true;
        }

        var value = string.Join(",", request.DockAppsOrder.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
        if (existing == null)
        {
            _context.SystemSettings.Add(new SystemSetting
            {
                Key = key,
                Value = value,
                Group = "UserPreference",
                Description = $"ترتيب الشريط السفلي للمستخدم {request.UserId}"
            });
        }
        else
        {
            existing.Value = value;
            existing.Group = "UserPreference";
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
