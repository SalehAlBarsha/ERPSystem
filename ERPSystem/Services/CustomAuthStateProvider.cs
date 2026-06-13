using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components.Authorization;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace ERPSystem.Services;

public class CustomAuthStateProvider : AuthenticationStateProvider
{
    private readonly HttpClient _httpClient;
    private readonly AuthService _authService;
    private readonly IConfiguration _configuration;
    private readonly UserSession _userSession;
    private bool _hasRefreshedOnLoad = false;

    public string? CachedToken => _userSession.Token;

    public CustomAuthStateProvider(HttpClient httpClient, AuthService authService, IConfiguration configuration, UserSession userSession)
    {
        _httpClient = httpClient;
        _authService = authService;
        _configuration = configuration;
        _userSession = userSession;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await _authService.GetTokenAsync();

        if (string.IsNullOrWhiteSpace(token))
        {
            _userSession.Token = null;
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }

        if (!_hasRefreshedOnLoad)
        {
            _hasRefreshedOnLoad = true;
            try
            {
                var refreshed = await _authService.RefreshTokenAsync();
                if (refreshed)
                {
                    token = await _authService.GetTokenAsync();
                }
                else if (IsTokenExpired(token!))
                {
                    // Only force logout if the token has actually expired
                    _userSession.Token = null;
                    _ = _authService.LogoutAsync();
                    return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
                }
            }
            catch
            {
                // Ignore network errors, fall back to current token
            }
        }

        _userSession.Token = token;
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("bearer", token);

        try
        {
            var claims = ParseClaimsFromJwt(token!);
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "jwt", ClaimTypes.Name, ClaimTypes.Role)));
        }
        catch
        {
            // If token is corrupted/invalid, clear it and return anonymous state
            _userSession.Token = null;
            _ = _authService.LogoutAsync();
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }
    }

    public void NotifyUserAuthentication(string token)
    {
        _userSession.Token = token;
        var authenticatedUser = new ClaimsPrincipal(new ClaimsIdentity(ParseClaimsFromJwt(token), "jwt", ClaimTypes.Name, ClaimTypes.Role));
        var authState = Task.FromResult(new AuthenticationState(authenticatedUser));
        NotifyAuthenticationStateChanged(authState);
    }

    public void NotifyUserLogout()
    {
        _userSession.Token = null;
        var anonymousUser = new ClaimsPrincipal(new ClaimsIdentity());
        var authState = Task.FromResult(new AuthenticationState(anonymousUser));
        NotifyAuthenticationStateChanged(authState);
    }

    public async Task ForceRefreshStateAsync()
    {
        try
        {
            var refreshed = await _authService.RefreshTokenAsync();
            if (refreshed)
            {
                var token = await _authService.GetTokenAsync();
                if (!string.IsNullOrEmpty(token))
                {
                    NotifyUserAuthentication(token);
                }
            }
        }
        catch
        {
            // Ignore refresh errors
        }
    }

    private bool IsTokenExpired(string token)
    {
        try
        {
            var claims = ParseClaimsManually(token);
            var expClaim = claims.FirstOrDefault(c => c.Type == "exp");
            if (expClaim != null && long.TryParse(expClaim.Value, out var expUnix))
            {
                var expTime = DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime;
                return expTime <= DateTime.UtcNow;
            }
        }
        catch
        {
            return true;
        }
        return true;
    }

    private IEnumerable<Claim> ParseClaimsFromJwt(string jwt)
    {
        // For UI client, we decode the claims manually without validating signature.
        // The API project is responsible for validating the signature of the token on every request.
        return ParseClaimsManually(jwt);
    }

    private IEnumerable<Claim> ParseClaimsManually(string jwt)
    {
        Console.WriteLine("[Auth Debug] Parsing claims manually on client-side.");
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
                        Console.WriteLine($"[Auth Debug] Manual Claim (Array): {claimType} = {item}");
                        claims.Add(new Claim(claimType, item.ToString()));
                    }
                }
                else
                {
                    Console.WriteLine($"[Auth Debug] Manual Claim: {claimType} = {value}");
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
    // Dummy comment to change build hash
}
