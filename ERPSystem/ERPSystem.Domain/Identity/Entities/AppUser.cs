using ERPSystem.Domain.Common;
using System;

namespace ERPSystem.Domain.Identity.Entities;

public class AppUser : AuditableEntity
{
    public string Username { get; set; } = string.Empty;
    public string FullNameAr { get; set; } = string.Empty;
    public string? FullNameEn { get; set; }
    public string Email { get; set; } = string.Empty;
    [global::System.Text.Json.Serialization.JsonIgnore]
    public string PasswordHash { get; set; } = string.Empty;
    [global::System.Text.Json.Serialization.JsonIgnore]
    public string? PosPinHash { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }
    public int FailedLoginAttempts { get; set; } = 0;
    public DateTime? LockoutEnd { get; set; }
    
    // Navigation
    public ICollection<AppRole> Roles { get; set; } = new List<AppRole>();
}
