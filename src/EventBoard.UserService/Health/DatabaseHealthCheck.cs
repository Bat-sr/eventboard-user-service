using EventBoard.UserService.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EventBoard.UserService.Health;

/// <summary>Readiness check: can the app reach its own database?</summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly UsersDbContext _db;

    public DatabaseHealthCheck(UsersDbContext db)
    {
        _db = db;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("Database reachable")
                : HealthCheckResult.Unhealthy("Database not reachable");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database check failed", ex);
        }
    }
}
