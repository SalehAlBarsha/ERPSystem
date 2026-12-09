using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;
using System.Net;
using ERPSystem.Application;
using ERPSystem.Infrastructure.Data;
using ERPSystem.Infrastructure.Services;
using ERPSystem.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using MudBlazor.Services;
using MudBlazor;
using Microsoft.AspNetCore.Components.Authorization;
using ERPSystem.Services;
using ERPSystem.Server.Components;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

// Configure EF Core with SQL Server (same as API)
// Response Compression (Brotli + Gzip) for faster Blazor & static delivery
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);

builder.Services.AddDbContext<ERPDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql =>
        {
            sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            sql.CommandTimeout(120);
        }));

builder.Services.AddScoped<IERPDbContext>(provider => provider.GetRequiredService<ERPDbContext>());
builder.Services.AddScoped<IJournalEntryBulkInserter, SqlBulkJournalEntryInserter>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, ERPSystem.Server.Security.ServerCurrentUserService>();
builder.Services.AddApplication();

// Register MudBlazor Services
builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomLeft;
    config.SnackbarConfiguration.PreventDuplicates = false;
    config.SnackbarConfiguration.NewestOnTop = false;
    config.SnackbarConfiguration.ShowCloseIcon = true;
});

// Register Authentication Services
builder.Services.AddScoped<UserSession>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<SystemSettingsStateService>();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = "CustomScheme";
})
.AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ERPSystem.Server.Security.CustomAuthHandler>("CustomScheme", null);

builder.Services.AddAuthorization();

// Register HttpClient to communicate with ERPSystem.API using IHttpMessageHandlerFactory pooling
builder.Services.AddHttpClient("ERPApi")
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All
    });
builder.Services.AddScoped<AuthTokenHandler>();
builder.Services.AddScoped(sp =>
{
    var handler = sp.GetRequiredService<AuthTokenHandler>();
    if (handler.InnerHandler == null)
    {
        handler.InnerHandler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("ERPApi");
    }
    var baseUrl = builder.Configuration["ApiSettings:BaseUrl"] ?? "https://localhost:7107";
    return new HttpClient(handler)
    {
        BaseAddress = new Uri(baseUrl),
        Timeout = TimeSpan.FromMinutes(10)
    };
});

// Register Custom Authorization Providers
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, ERPSystem.Security.PermissionPolicyProvider>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ERPSystem.Security.PermissionAuthorizationHandler>();

// Register Procurement Services
builder.Services.AddScoped<ERPSystem.Services.Procurement.IProcurementService, ERPSystem.Services.Procurement.ProcurementService>();

// Register POS Services (some might be resolved on server during prerendering)
builder.Services.AddScoped<PosLocalStorageService>();
builder.Services.AddScoped<PosHardwareService>();
builder.Services.AddScoped<PosApiService>();
builder.Services.AddScoped<PosSyncService>();
builder.Services.AddScoped<PosOfflineService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseResponseCompression();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.MapStaticAssets();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(ERPSystem.Pages.NotFound).Assembly)
    .AllowAnonymous();

app.Run();
