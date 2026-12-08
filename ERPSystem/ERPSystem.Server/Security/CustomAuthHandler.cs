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
         var keyBytes = Encoding.ASCII.GetBytes(_configuration["Jwt:Key"] ?? "default_very_long_secret_key_for_erp_system_123");
         var tokenHandler = new JwtSecurityTokenHandler();
         var validationParameters = new TokenValidationParameters
         {
             ValidateIssuerSigningKey = true,
             IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
             ValidateIssuer = !string.IsNullOrEmpty(_configuration["Jwt:Issuer"]),
             ValidIssuer = _configuration["Jwt:Issuer"],
             ValidateAudience = !string.IsNullOrEmpty(_configuration["Jwt:Audience"]),
             ValidAudience = _configuration["Jwt:Audience"],
             ValidateLifetime = true,
             ClockSkew = TimeSpan.Zero
         };

         var principal = tokenHandler.ValidateToken(jwt, validationParameters, out _);
         return principal.Claims;
     }
}
