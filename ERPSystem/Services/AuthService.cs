using System.Net.Http.Json;
using System.Threading.Tasks;
using ERPSystem.Application.Identity.Auth.Commands;
using ERPSystem.Application.Identity.Auth.DTOs;
using Microsoft.JSInterop;

namespace ERPSystem.Services;

public class AuthService
{
    private readonly HttpClient _httpClient;
    private readonly IJSRuntime _jsRuntime;

    public AuthService(HttpClient httpClient, IJSRuntime jsRuntime)
    {
        _httpClient = httpClient;
        _jsRuntime = jsRuntime;
    }

    public async Task<LoginResponseDto?> LoginAsync(LoginCommand loginModel)
    {
        var response = await _httpClient.PostAsJsonAsync("api/Auth/login", loginModel);

        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
            if (result != null)
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.setItem", "authToken", result.Token);
                return result;
            }
        }
        else
        {
            var error = await response.Content.ReadAsStringAsync();
            if (!string.IsNullOrEmpty(error))
            {
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(error);
                    if (doc.RootElement.TryGetProperty("error", out var errProp) || doc.RootElement.TryGetProperty("Error", out errProp))
                    {
                        throw new System.Exception(errProp.GetString());
                    }
                }
                catch (System.Text.Json.JsonException)
                {
                    // Fallback to raw error text if it's not valid JSON
                }

                throw new System.Exception(error);
            }
        }

        
        return null;
    }

    public async Task LogoutAsync()
    {
        try
        {
            await _httpClient.PostAsync("api/Auth/logout", null);
        }
        catch
        {
            // Ignore network errors during logout cleanup
        }
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "authToken");
    }

    public async Task<string?> GetTokenAsync()
    {
        try
        {
            return await _jsRuntime.InvokeAsync<string>("localStorage.getItem", "authToken");
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> RefreshTokenAsync()
    {
        var token = await GetTokenAsync();
        if (string.IsNullOrEmpty(token)) return false;

        // Ensure we send the current token in header for [Authorize]
        _httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("bearer", token);
        var response = await _httpClient.PostAsync("api/Auth/refresh-token", null);

        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
            if (result != null)
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.setItem", "authToken", result.Token);
                return true;
            }
        }
        
        return false;
    }
}
