using ERPSystem.Domain.Common;
using System;

namespace ERPSystem.Domain.Identity.Entities;

public class AppUser : AuditableEntity
{
    public string Username { get; set; } = string.Empty;
    public string FullNameAr { get; set; } = string.Empty;
    public string? FullNameEn { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }
    
    // Navigation
    public int RoleId { get; set; }
    public AppRole Role { get; set; } = null!;
}
