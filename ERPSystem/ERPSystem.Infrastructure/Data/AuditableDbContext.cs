using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Infrastructure.Data;

public class AuditableDbContext
{
    // This static method can be called from ERPDbContext's SaveChangesAsync override
    public static List<AuditLog> GetAuditEntries(ChangeTracker changeTracker, string? userName)
    {
        var auditEntries = new List<AuditLog>();
        changeTracker.DetectChanges();

        foreach (var entry in changeTracker.Entries())
        {
            // Skip audit log entries themselves and refresh tokens
            if (entry.Entity is AuditLog || entry.Entity is UserRefreshToken)
                continue;

            // Skip per-user dock preference noise in global audit log
            if (entry.Entity is SystemSetting sysSetting &&
                (sysSetting.Group == "UserPreference" || sysSetting.Key.StartsWith("Dock_Apps_Order_User_", StringComparison.OrdinalIgnoreCase)))
                continue;

            if (entry.State == EntityState.Detached || entry.State == EntityState.Unchanged)
                continue;

            var entityType = entry.Metadata.Name == "AppRoleAppUser" ? "UserRole" : entry.Entity.GetType().Name;
            var entityId = entry.Entity is SystemSetting s ? s.Key : GetPrimaryKeyValue(entry);

            var auditLog = new AuditLog
            {
                UserName = userName ?? "System",
                EntityType = entityType,
                EntityId = entityId,
                Timestamp = DateTime.UtcNow,
                Action = entry.State switch
                {
                    EntityState.Added => "Create",
                    EntityState.Modified => "Update",
                    EntityState.Deleted => "Delete",
                    _ => "Unknown"
                }
            };

            if (entry.State == EntityState.Modified)
            {
                var oldValues = new Dictionary<string, object?>();
                var newValues = new Dictionary<string, object?>();

                foreach (var property in entry.Properties)
                {
                    if (property.IsModified)
                    {
                        if (property.Metadata.Name == "LastLoginAt" || property.Metadata.Name == "PasswordHash" || 
                            property.Metadata.Name == "ConcurrencyStamp" || property.Metadata.Name == "SecurityStamp")
                            continue;

                        oldValues[property.Metadata.Name] = property.OriginalValue;
                        newValues[property.Metadata.Name] = property.CurrentValue;
                    }
                }

                if (oldValues.Count == 0 && newValues.Count == 0)
                    continue;

                auditLog.OldValues = oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues, new JsonSerializerOptions { WriteIndented = true }) : null;
                auditLog.NewValues = newValues.Count > 0 ? JsonSerializer.Serialize(newValues, new JsonSerializerOptions { WriteIndented = true }) : null;
            }
            else if (entry.State == EntityState.Added)
            {
                var newValues = new Dictionary<string, object?>();
                foreach (var property in entry.Properties)
                {
                    newValues[property.Metadata.Name] = property.CurrentValue;
                }
                auditLog.NewValues = JsonSerializer.Serialize(newValues, new JsonSerializerOptions { WriteIndented = true });
            }
            else if (entry.State == EntityState.Deleted)
            {
                var oldValues = new Dictionary<string, object?>();
                foreach (var property in entry.Properties)
                {
                    oldValues[property.Metadata.Name] = property.OriginalValue;
                }
                auditLog.OldValues = JsonSerializer.Serialize(oldValues, new JsonSerializerOptions { WriteIndented = true });
            }

            auditEntries.Add(auditLog);
        }

        return auditEntries;
    }

    private static string? GetPrimaryKeyValue(EntityEntry entry)
    {
        try
        {
            var keyProperty = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey());
            return keyProperty?.CurrentValue?.ToString();
        }
        catch
        {
            return null;
        }
    }
}
