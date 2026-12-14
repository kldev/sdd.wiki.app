using SddWiki.Api.Health;
using SddWiki.Api.Startup.Pipeline;
using SddWiki.Api.Startup.Services;

// the Docker HEALTHCHECK runs the app with this argument: no curl in the image
if (args is [HealthProbe.Argument])
    return await HealthProbe.RunAsync();

var builder = WebApplication.CreateBuilder(args);
{
    builder.AddWikiPersistence(); // PostgreSQL through EF Core (migrations are applied by SddWiki.Migrator)
    builder.AddWikiApplication(); // Mediator handlers, one transaction per command, the clock
    builder.AddWikiSecurity(); // session cookie checked against wiki.sessions, bcrypt, policies
    builder.AddWikiBackups(); // S3 backups: nightly and on demand, restore of a space, in one background worker
    builder.AddWikiApi(); // problem+json, /openapi/v1.json, health checks
    builder.AddWikiMcp(); // /mcp for agents with a personal access token
}

var app = builder.Build();
{
    app.MapWikiEndpoints(); // /health, /openapi, /api/...
    app.MapWikiSpa(); // React from wwwroot, index.html for client routes
}

await app.RunAsync();
return 0;

/// <summary>Entry point; public for WebApplicationFactory in the API tests.</summary>
public partial class Program;
