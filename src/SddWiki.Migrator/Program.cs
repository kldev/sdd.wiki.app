using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SddWiki.Persistence;

// Installation step: `dotnet SddWiki.Migrator.dll` applies the pending EF migrations and exits.
// Exit code 0 lets docker compose start the app (depends_on: service_completed_successfully).
var builder = Host.CreateApplicationBuilder(args);
var connectionString = builder.Configuration.GetConnectionString(PersistenceSetup.ConnectionStringName)
    ?? throw new InvalidOperationException(
        $"Missing connection string ConnectionStrings:{PersistenceSetup.ConnectionStringName} (env ConnectionStrings__{PersistenceSetup.ConnectionStringName})."
    );
builder.Services.AddDbContext<WikiDbContext>(options => options.UseWikiDatabase(connectionString));

using var host = builder.Build();
var log = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("SddWiki.Migrator");

await using var scope = host.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();

var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
if (pending.Count == 0)
{
    log.UpToDate();
    return 0;
}

var names = string.Join(", ", pending);
log.Applying(pending.Count, names);
await db.Database.MigrateAsync();
log.Applied();
return 0;

internal static partial class MigratorLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Database is up to date, nothing to apply.")]
    public static partial void UpToDate(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying {Count} migration(s): {Migrations}")]
    public static partial void Applying(this ILogger logger, int count, string migrations);

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrations applied.")]
    public static partial void Applied(this ILogger logger);
}
