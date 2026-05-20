using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Roles.Commands;

public class UpdateRoleCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public string? Description { get; set; }
    public List<int> PermissionIds { get; set; } = new();
}

public class UpdateRoleCommandHandler : IRequestHandler<UpdateRoleCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateRoleCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await _context.AppRoles
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (role == null || role.IsSystem)
            return false;

        role.NameAr = request.NameAr;
        role.NameEn = request.NameEn;
        role.Description = request.Description;
        role.UpdatedAt = DateTime.UtcNow;

        // Remove old permissions
        role.Permissions.Clear();

        // Add new permissions
        foreach (var permissionId in request.PermissionIds)
        {
            role.Permissions.Add(new RolePermission { PermissionId = permissionId });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
