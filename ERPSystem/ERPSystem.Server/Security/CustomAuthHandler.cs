using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.Json;
using System;
using System.Linq;

namespace ERPSystem.Server.Security;

public class CustomAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public CustomAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Try to get token from Authorization header (if any API request is made)
        var authHeader = Request.Headers["Authorization"].ToString();
        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authHeader.Substring(7);
            try
            {
                var claims = ParseClaimsFromJwt(token);
                var identity = new ClaimsIdentity(claims, "jwt");
                var principal = new ClaimsPrincipal(identity);
                var ticket = new AuthenticationTicket(principal, "CustomScheme");
                return Task.FromResult(AuthenticateResult.Success(ticket));
            }
            catch
            {
                // Fallback to anonymous on token error
            }
        }

        // Return success with an anonymous principal so ASP.NET Core doesn't block Blazor rendering
        var anonymousIdentity = new ClaimsIdentity(); // Unauthenticated
        var anonymousPrincipal = new ClaimsPrincipal(anonymousIdentity);
        var anonymousTicket = new AuthenticationTicket(anonymousPrincipal, "CustomScheme");
        return Task.FromResult(AuthenticateResult.Success(anonymousTicket));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        // Do not redirect or alter response. Let Blazor's Router/Routes.razor handle 
        // redirecting the user to /login inside the browser.
        return Task.CompletedTask;
    }

    private IEnumerable<Claim> ParseClaimsFromJwt(string jwt)
    {
        var claims = new List<Claim>();
        var payload = jwt.Split('.')[1];
        var jsonBytes = ParseBase64WithoutPadding(payload);
        var keyValuePairs = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonBytes);

        if (keyValuePairs != null)
        {
            keyValuePairs.TryGetValue(ClaimTypes.Role, out object? roles);
            if (roles != null)
            {
                if (roles.ToString()!.Trim().StartsWith("["))
                {
                    var parsedRoles = JsonSerializer.Deserialize<string[]>(roles.ToString()!);
                    if (parsedRoles != null)
                    {
                        foreach (var parsedRole in parsedRoles)
                        {
                            claims.Add(new Claim(ClaimTypes.Role, parsedRole));
                        }
                    }
                }
                else
                {
                    claims.Add(new Claim(ClaimTypes.Role, roles.ToString()!));
                }
                keyValuePairs.Remove(ClaimTypes.Role);
            }

            keyValuePairs.TryGetValue("Permission", out object? permissions);
            if (permissions != null)
            {
                if (permissions.ToString()!.Trim().StartsWith("["))
                {
                    var parsedPermissions = JsonSerializer.Deserialize<string[]>(permissions.ToString()!);
                    if (parsedPermissions != null)
                    {
                        foreach (var parsedPermission in parsedPermissions)
                        {
                            claims.Add(new Claim("Permission", parsedPermission));
                        }
                    }
                }
                else
                {
                    claims.Add(new Claim("Permission", permissions.ToString()!));
                }
                keyValuePairs.Remove("Permission");
            }

            claims.AddRange(keyValuePairs.Select(kvp => new Claim(kvp.Key, kvp.Value.ToString()!)));
        }

        return claims;
    }

    private byte[] ParseBase64WithoutPadding(string base64)
    {
        base64 = base64.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }
        return Convert.FromBase64String(base64);
    }
}
