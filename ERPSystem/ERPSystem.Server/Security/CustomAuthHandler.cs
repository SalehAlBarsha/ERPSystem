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
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace ERPSystem.Server.Security;

public class CustomAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IConfiguration _configuration;

    public CustomAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IConfiguration configuration)
        : base(options, logger, encoder)
    {
        _configuration = configuration;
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
                 var identity = new ClaimsIdentity(claims, "jwt", ClaimTypes.Name, ClaimTypes.Role);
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
         return ParseClaimsManually(jwt);
     }

     private IEnumerable<Claim> ParseClaimsManually(string jwt)
     {
         var claims = new List<Claim>();
         var payload = jwt.Split('.')[1];
         var jsonBytes = ParseBase64WithoutPadding(payload);

         using (var doc = JsonDocument.Parse(jsonBytes))
         {
             foreach (var element in doc.RootElement.EnumerateObject())
             {
                 var key = element.Name;
                 var value = element.Value;

                 // Map short JWT keys to standard .NET XML ClaimTypes
                 string claimType = key switch
                 {
                     "sub" => ClaimTypes.NameIdentifier,
                     "unique_name" => ClaimTypes.Name,
                     "name" => ClaimTypes.Name,
                     "role" => ClaimTypes.Role,
                     "roles" => ClaimTypes.Role,
                     _ => key
                 };

                 if (value.ValueKind == JsonValueKind.Array)
                 {
                     foreach (var item in value.EnumerateArray())
                     {
                         claims.Add(new Claim(claimType, item.ToString()));
                     }
                 }
                 else
                 {
                     claims.Add(new Claim(claimType, value.ToString()));
                 }
             }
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
