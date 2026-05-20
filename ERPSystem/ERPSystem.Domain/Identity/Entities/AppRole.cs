using ERPSystem.Domain.Common;
using System.Collections.Generic;

namespace ERPSystem.Domain.Identity.Entities;

public class AppRole : AuditableEntity
{
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    
    // Navigation
    public ICollection<AppUser> Users { get; set; } = new List<AppUser>();
    public ICollection<RolePermission> Permissions { get; set; } = new List<RolePermission>();
}
