using ERPSystem.Infrastructure.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ERPSystem.API.Health;

public class DatabaseHealthCheck : IHealthCheck
{
    private readonly ERPDbContext _context;

    public DatabaseHealthCheck(ERPDbContext context)
    {
        _context = context;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _context.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("SQL Server database is reachable.")
                : HealthCheckResult.Unhealthy("Cannot connect to SQL Server database.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database health check failed.", ex);
        }
    }
}
