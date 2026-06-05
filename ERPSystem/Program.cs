using ERPSystem;
using ERPSystem.Layout;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using MudBlazor;
using ERPSystem.Services;
using Microsoft.AspNetCore.Components.Authorization;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Register HttpClient with AuthTokenHandler using AddHttpClient
builder.Services.AddTransient<AuthTokenHandler>();
builder.Services.AddHttpClient("ERPSystem.API", client => client.BaseAddress = new Uri("https://localhost:7107"))
    .AddHttpMessageHandler<AuthTokenHandler>();

builder.Services.AddScoped(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient("ERPSystem.API"));

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();
builder.Services.AddScoped<ERPSystem.Services.Procurement.IProcurementService, ERPSystem.Services.Procurement.ProcurementService>();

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

builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomLeft;
    config.SnackbarConfiguration.PreventDuplicates = false;
    config.SnackbarConfiguration.NewestOnTop = false;
    config.SnackbarConfiguration.ShowCloseIcon = true;
});

await builder.Build().RunAsync();
