using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Threading.Tasks;
using System.Linq;
using System.Security.Claims;

namespace ERPSystem.Security;

public class PermissionRequirement : IAuthorizationRequirement
{
    public string Permission { get; }

    public PermissionRequirement(string permission)
    {
        Permission = permission;
    }
}

public class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    public DefaultAuthorizationPolicyProvider FallbackPolicyProvider { get; }

    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        FallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => FallbackPolicyProvider.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => FallbackPolicyProvider.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith("Permissions", StringComparison.OrdinalIgnoreCase) || 
            policyName.Contains("."))
        {
            var policy = new AuthorizationPolicyBuilder();
            policy.AddRequirements(new PermissionRequirement(policyName));
            return Task.FromResult<AuthorizationPolicy?>(policy.Build());
        }

        return FallbackPolicyProvider.GetPolicyAsync(policyName);
    }
}

public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User == null)
        {
            Console.WriteLine("[Auth Debug Handler] User is null.");
            return Task.CompletedTask;
        }

        Console.WriteLine($"[Auth Debug Handler] Checking permission requirement: '{requirement.Permission}' for user '{context.User.Identity?.Name}' (Authenticated: {context.User.Identity?.IsAuthenticated})");

        foreach (var claim in context.User.Claims)
        {
            Console.WriteLine($"[Auth Debug Handler] User Claim - Type: '{claim.Type}', Value: '{claim.Value}'");
        }

        // Safety bypass for administrators
        if (context.User.IsInRole("System Admin") || 
            context.User.IsInRole("Admin") || 
            context.User.IsInRole("مدير النظام") ||
            context.User.HasClaim(ClaimTypes.Role, "System Admin") || 
            context.User.HasClaim(ClaimTypes.Role, "Admin") ||
            context.User.HasClaim(ClaimTypes.Role, "مدير النظام"))
        {
            Console.WriteLine("[Auth Debug Handler] Administrator bypass triggered. Succeeding requirement.");
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var permissionClaims = context.User.Claims
            .Where(c => string.Equals(c.Type, "Permission", StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (permissionClaims.Contains(requirement.Permission))
        {
            Console.WriteLine($"[Auth Debug Handler] Permission '{requirement.Permission}' found. Succeeding requirement.");
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        Console.WriteLine($"[Auth Debug Handler] Permission '{requirement.Permission}' NOT found. Access denied.");
        return Task.CompletedTask;
    }
}
