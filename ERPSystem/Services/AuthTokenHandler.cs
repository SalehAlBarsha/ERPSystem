using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace ERPSystem.Services;

public class AuthTokenHandler : DelegatingHandler
{
    private readonly UserSession _userSession;
    private readonly IJSRuntime _jsRuntime;
    private readonly NavigationManager _navigationManager;

    public AuthTokenHandler(UserSession _session, IJSRuntime jsRuntime, NavigationManager navigationManager)
    {
        _userSession = _session;
        _jsRuntime = jsRuntime;
        _navigationManager = navigationManager;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var requestUrl = request.RequestUri?.ToString() ?? "";
        bool isAuthEndpoint = requestUrl.Contains("api/Auth/login") || requestUrl.Contains("api/Auth/refresh-token");

        if (isAuthEndpoint)
        {
            // Bypass token retrieval to prevent infinite recursion deadlock during login/refresh
            return await base.SendAsync(request, cancellationToken);
        }

        string? token = _userSession.Token;

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            if (!string.IsNullOrEmpty(_userSession.Token))
            {
                try
                {
                    await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "authToken");
                    _userSession.Token = null;
                }
                catch
                {
                    // JSInterop might fail if page is unloading
                }
            }
            _navigationManager.NavigateTo("/login");
        }

        return response;
    }
}

