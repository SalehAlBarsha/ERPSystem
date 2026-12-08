using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using MudBlazor;
using ERPSystem.Services;
using Microsoft.AspNetCore.Components.Authorization;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// Register MudBlazor Services
builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomLeft;
    config.SnackbarConfiguration.PreventDuplicates = false;
    config.SnackbarConfiguration.NewestOnTop = false;
    config.SnackbarConfiguration.ShowCloseIcon = true;
});

// Register HttpClient with AuthTokenHandler for API calls
builder.Services.AddScoped<UserSession>();
builder.Services.AddScoped<AuthTokenHandler>();
builder.Services.AddScoped(sp =>
{
    var handler = sp.GetRequiredService<AuthTokenHandler>();
    if (handler.InnerHandler == null)
    {
        handler.InnerHandler = new HttpClientHandler();
    }
    var baseUrl = builder.Configuration["ApiSettings:BaseUrl"] ?? "https://localhost:7107";
    return new HttpClient(handler)
    {
        BaseAddress = new Uri(baseUrl)
    };
});

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<SystemSettingsStateService>();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();

// Register POS Services
builder.Services.AddScoped<PosLocalStorageService>();
builder.Services.AddScoped<PosHardwareService>();
builder.Services.AddScoped<PosApiService>();
builder.Services.AddScoped<PosSyncService>();
builder.Services.AddScoped<PosOfflineService>();

builder.Services.AddAuthorizationCore();

// Register Custom Authorization Providers
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, ERPSystem.Security.PermissionPolicyProvider>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ERPSystem.Security.PermissionAuthorizationHandler>();

await builder.Build().RunAsync();
