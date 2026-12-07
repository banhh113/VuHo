using CLBVo.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CLBVo.Services;

public sealed class DatabaseReadinessHealthCheck : IHealthCheck
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DatabaseReadinessHealthCheck> _logger;

    public DatabaseReadinessHealthCheck(
        IServiceScopeFactory scopeFactory,
        ILogger<DatabaseReadinessHealthCheck> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (await db.Database.CanConnectAsync(cancellationToken))
                return HealthCheckResult.Healthy();

            _logger.LogWarning("Database readiness probe could not connect to SQL Server.");
            return HealthCheckResult.Unhealthy("Database is unavailable.");
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Database readiness probe failed.");
            return HealthCheckResult.Unhealthy("Database is unavailable.");
        }
    }
}
