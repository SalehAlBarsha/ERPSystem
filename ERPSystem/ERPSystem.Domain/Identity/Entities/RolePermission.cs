using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Identity.Entities;

public class RolePermission : BaseEntity
{
    public int RoleId { get; set; }
    public AppRole Role { get; set; } = null!;
    
    public int PermissionId { get; set; }
    public Permission Permission { get; set; } = null!;
}
