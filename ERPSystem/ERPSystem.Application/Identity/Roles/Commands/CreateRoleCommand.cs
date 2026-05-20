using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Roles.Commands;

public class CreateRoleCommand : IRequest<int>
{
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public string? Description { get; set; }
    public List<int> PermissionIds { get; set; } = new();
}

public class CreateRoleCommandHandler : IRequestHandler<CreateRoleCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateRoleCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        var role = new AppRole
        {
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Description = request.Description,
            IsSystem = false,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var permissionId in request.PermissionIds)
        {
            role.Permissions.Add(new RolePermission { PermissionId = permissionId });
        }

        _context.AppRoles.Add(role);
        await _context.SaveChangesAsync(cancellationToken);

        return role.Id;
    }
}
