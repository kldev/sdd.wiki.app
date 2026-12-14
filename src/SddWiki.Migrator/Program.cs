using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SddWiki.Domain.Accounts;
using SddWiki.Migrator;
using SddWiki.Persistence;
using SddWiki.Persistence.Accounts;

// Installation step: `dotnet SddWiki.Migrator.dll` applies the pending EF migrations, creates the owner account on the
// first run (settings Owner:Login, Owner:FullName, Owner:Email) and exits. Exit code 0 lets docker compose start the app
// (depends_on: service_completed_successfully). `--reset-owner-password` gives the owner a new temporary password;
// `--seed` (Development only) adds the development accounts with the password wiki123 after the owner step;
// `--seed-demo` adds them and the demo content (the IT department wiki). In Development the owner comes from the
// repository .env (OWNER_*), the same file docker compose reads.
var reset = args.Contains(OwnerCommand.ResetOption);
var demo = args.Contains(SeedCommand.DemoOption);
var seed = demo || args.Contains(SeedCommand.Option);
string[] ownOptions = [OwnerCommand.ResetOption, SeedCommand.Option, SeedCommand.DemoOption];

// settings from the program's own folder (appsettings*.json are copied there), so `dotnet run --project ...` from the
// repository root reads them too - not only from src/SddWiki.Migrator or /app/migrator in the image
var builder = Host.CreateApplicationBuilder(
    new HostApplicationBuilderSettings
    {
        Args = args.Where(a => !ownOptions.Contains(a)).ToArray(),
        ContentRootPath = AppContext.BaseDirectory,
    }
);
if (builder.Environment.IsDevelopment() && DotEnvSettings.AddTo(builder.Configuration) is { } dotEnv)
    Console.WriteLine($"  Owner settings from {dotEnv}");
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
    log.UpToDate();
else
{
    var names = string.Join(", ", pending);
    log.Applying(pending.Count, names);
    await db.Database.MigrateAsync();
    log.Applied();
}

var owner = builder.Configuration.GetSection(OwnerSettings.Section).Get<OwnerSettings>() ?? new OwnerSettings();
var policy = new PasswordPolicy(builder.Configuration.GetValue(PasswordPolicy.MinLengthSetting, PasswordPolicy.DefaultMinLength));

// the owner first, always from the settings; the seed only adds the other accounts
var ownerResult = await OwnerCommand.RunAsync(db, owner, policy, reset, log, CancellationToken.None);
if (ownerResult != 0 || !seed)
    return ownerResult;
return await SeedCommand.RunAsync(db, builder.Environment, demo, log, CancellationToken.None);

internal static partial class MigratorLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Database is up to date, nothing to apply.")]
    public static partial void UpToDate(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying {Count} migration(s): {Migrations}")]
    public static partial void Applying(this ILogger logger, int count, string migrations);

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrations applied.")]
    public static partial void Applied(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Accounts already exist, the owner is not created again.")]
    public static partial void OwnerExists(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Owner account refused: {Code} - {Detail}")]
    public static partial void OwnerRefused(this ILogger logger, string code, string detail);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "{Option} refused in environment {Environment}: development data only (DOTNET_ENVIRONMENT=Development)."
    )]
    public static partial void SeedRefused(this ILogger logger, string option, string environment);
}
