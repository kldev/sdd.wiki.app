using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace SddWiki.Api.Health;

public static class HealthEndpoints
{
    public const string ReadyTag = "ready";

    extension(WebApplication app)
    {
        /// <summary>/health/live: the process answers. /health/ready: the database answers and is migrated.</summary>
        public void MapHealthEndpoints()
        {
            app.MapHealthChecks(ApiEndpoints.Health.Live, new HealthCheckOptions { Predicate = _ => false });
            app.MapHealthChecks(ApiEndpoints.Health.Ready, new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) });
        }
    }
}
