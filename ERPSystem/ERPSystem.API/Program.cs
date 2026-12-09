using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;
using ERPSystem.API.BackgroundServices;
using ERPSystem.API.Health;
using ERPSystem.Application;
using ERPSystem.Application.Common.Exceptions;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Infrastructure.Data;
using ERPSystem.Infrastructure.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Allow large Excel uploads (up to 250 MB for 500,000+ journal entry rows)
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 262_144_000; // 250 MB
});

// Add services to the container.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });
builder.Services.AddOpenApi();

// Configure EF Core with SQL Server
// Response Compression (Brotli + Gzip) to cut JSON/Excel transfer size by 70-85%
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
builder.Services.AddScoped<ICurrentUserService, ERPSystem.API.Security.HttpContextCurrentUserService>();
builder.Services.AddApplication();

// Background automation & large-file import services
builder.Services.AddSingleton<JournalImportJobQueue>();
builder.Services.AddHostedService<JournalImportBackgroundService>();
builder.Services.AddHostedService<RecurringJournalBackgroundService>();

// Health Checks
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("sqlserver");

// Register Custom Authorization Providers
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, ERPSystem.API.Security.PermissionPolicyProvider>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ERPSystem.API.Security.PermissionAuthorizationHandler>();

// JWT Authentication (require strong configured key in Production)
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Jwt:Key must be configured with at least 32 characters in non-Development environments.");
    }
    jwtKey = "default_very_long_secret_key_for_erp_system_123";
}
var key = Encoding.UTF8.GetBytes(jwtKey);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidateAudience = true,
        ValidAudience = builder.Configuration["Jwt:Audience"],
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        var origins = configuredOrigins is { Length: > 0 }
            ? configuredOrigins
            : new[]
            {
                "https://localhost:7015",
                "http://localhost:5054",
                "https://localhost:5001",
                "https://localhost:56686",
                "http://localhost:56687"
            };

        policy.WithOrigins(origins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

// Configure Rate Limiting
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("AuthPolicy", opt =>
    {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueLimit = 0;
        opt.QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst;
    });
    options.AddFixedWindowLimiter("HeavyExportImportPolicy", opt =>
    {
        opt.PermitLimit = 15;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueLimit = 0;
        opt.QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst;
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

var app = builder.Build();

// Initialize Database with Seed Data
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<ERPDbContext>();

    try
    {
        context.Database.Migrate();
        DbInitializer.Initialize(context);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Warning: Database initialization skipped - {ex.Message}");
    }
}

// Centralized Exception Handling
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.ContentType = "application/json";
        var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        var ex = feature?.Error;

        var (statusCode, message) = ex switch
        {
            ValidationException vex => (StatusCodes.Status400BadRequest, vex.Message),
            BusinessRuleException bex => (StatusCodes.Status400BadRequest, bex.Message),
            NotFoundException nex => (StatusCodes.Status404NotFound, nex.Message),
            ForbiddenAccessException fex => (StatusCodes.Status403Forbidden, fex.Message),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "ليس لديك صلاحية للوصول إلى هذا المورد."),
            ConflictException cex => (StatusCodes.Status409Conflict, cex.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "تم تعديل السجل من قبل مستخدم آخر. يرجى تحديث الصفحة والمحاولة مرة أخرى."),
            _ => (StatusCodes.Status500InternalServerError,
                app.Environment.IsDevelopment()
                    ? ex?.Message ?? "حدث خطأ داخلي في الخادم."
                    : "حدث خطأ داخلي في الخادم.")
        };

        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(new { error = message });
    });
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseResponseCompression();
app.UseCors("AllowBlazorClient");
app.UseRateLimiter();

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// Set current user on DbContext for audit logging
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var dbContext = context.RequestServices.GetRequiredService<ERPDbContext>();
        var userName = context.User.Identity.Name ?? "Unknown";
        dbContext.SetCurrentUser(userName);
    }
    await next();
});

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
