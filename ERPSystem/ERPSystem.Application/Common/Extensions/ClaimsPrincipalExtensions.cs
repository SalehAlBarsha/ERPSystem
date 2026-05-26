using System.Linq;
using System.Security.Claims;

namespace ERPSystem.Application.Common.Extensions;

/// <summary>
/// Extension methods for ClaimsPrincipal to provide consistent authorization checks
/// across the application. Eliminates duplicated admin-check logic in controllers.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Checks if the current user has a System Admin role.
    /// Uses role claims only (NOT username) to avoid security vulnerabilities.
    /// </summary>
    public static bool IsSystemAdmin(this ClaimsPrincipal user)
    {
        return user.IsInRole("Admin") 
            || user.IsInRole("System Admin") 
            || user.IsInRole("مدير النظام");
    }

    /// <summary>
    /// Gets the current user's ID from claims.
    /// </summary>
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var claim = user.FindFirst(ClaimTypes.NameIdentifier);
        if (claim != null && int.TryParse(claim.Value, out int userId))
            return userId;
        return 0;
    }

    /// <summary>
    /// Gets the current user's ID as string from claims.
    /// </summary>
    public static string? GetUserIdString(this ClaimsPrincipal user)
    {
        return user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    /// <summary>
    /// Gets the current user's username from claims.
    /// </summary>
    public static string? GetUsername(this ClaimsPrincipal user)
    {
        return user.FindFirst(ClaimTypes.Name)?.Value;
    }

    /// <summary>
    /// Checks if the user has a specific permission claim.
    /// </summary>
    public static bool HasPermission(this ClaimsPrincipal user, string permission)
    {
        return user.Claims
            .Any(c => string.Equals(c.Type, "Permission", StringComparison.OrdinalIgnoreCase) 
                    && string.Equals(c.Value, permission, StringComparison.OrdinalIgnoreCase));
    }
}
