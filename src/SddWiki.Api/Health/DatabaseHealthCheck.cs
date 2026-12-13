using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SddWiki.Persistence;

namespace SddWiki.Api.Health;

/// <summary>
/// Ready only when the database answers and has every migration this build knows about.
/// The Api never migrates: a pending migration means the Migrator step was skipped, so the app must not take traffic.
/// </summary>
internal sealed class DatabaseHealthCheck(WikiDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!await db.Database.CanConnectAsync(cancellationToken))
            return HealthCheckResult.Unhealthy("The database does not answer.");

        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        return pending.Count == 0
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"Run SddWiki.Migrator first: {pending.Count} migration(s) pending ({pending[^1]}).");
    }
}
