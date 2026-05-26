using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components.WebAssembly.Http;
using Microsoft.AspNetCore.Components;

namespace ERPSystem.Services;

public class AuthTokenHandler : DelegatingHandler
{
    private readonly IJSRuntime _jsRuntime;
    private readonly NavigationManager _navigationManager;

    public AuthTokenHandler(IJSRuntime jsRuntime, NavigationManager navigationManager)
    {
        _jsRuntime = jsRuntime;
        _navigationManager = navigationManager;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);
        try
        {
            var token = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", cancellationToken, "authToken");

            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }
        catch
        {
            // During prerendering, JSInterop might not be available
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            var requestUrl = request.RequestUri?.ToString() ?? "";
            // Do not redirect on login or refresh-token endpoint failures
            if (!requestUrl.Contains("api/Auth/login") && !requestUrl.Contains("api/Auth/refresh-token"))
            {
                try
                {
                    await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "authToken");
                    _navigationManager.NavigateTo("/login", true);
                }
                catch
                {
                    // JSInterop might fail if page is unloading
                }
            }
        }

        return response;
    }
}
