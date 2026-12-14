using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;
using SddWiki.Persistence.Security;
using Testcontainers.PostgreSql;

namespace SddWiki.Api.Tests;

/// <summary>
/// One PostgreSQL (same major as docker-compose) for the whole test run. The database is migrated the way the
/// Migrator does it, because the Api itself never migrates. wwwroot is a temp folder with a stand-in index.html.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string IndexHtml = "<!doctype html><title>SDD Wiki test page</title>";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private readonly string _webRoot = Directory.CreateTempSubdirectory("sddwiki-wwwroot-").FullName;

    private string ConnectionString => _postgres.GetConnectionString();

    /// <summary>A client of a second app instance on an empty, never migrated database.</summary>
    public async Task<HttpClient> CreateClientOnEmptyDatabaseAsync()
    {
        var connectionString = await CreateEmptyDatabaseAsync();
        return WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:Wiki", connectionString)).CreateClient();
    }

    /// <summary>A new database with every migration applied and no data, for tests of the installation step.</summary>
    public async Task<WikiDbContext> CreateMigratedDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<WikiDbContext>();
        options.UseWikiDatabase(await CreateEmptyDatabaseAsync());
        var db = new WikiDbContext(options.Options);
        await db.Database.MigrateAsync();
        return db;
    }

    private async Task<string> CreateEmptyDatabaseAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "empty_" + Guid.NewGuid().ToString("N")[..8] };
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var create = new NpgsqlCommand($"CREATE DATABASE {builder.Database}", connection);
        await create.ExecuteNonQueryAsync();
        return builder.ConnectionString;
    }

    /// <summary>
    /// An account straight in the database, with a fresh login: own password (Active), or only a temporary one (Invited)
    /// when <paramref name="temporaryOnly"/>.
    /// </summary>
    public Task<string> CreateUserAsync(string password, bool temporaryOnly = false, GlobalRole role = GlobalRole.Member) =>
        CreateUserAsync(ConnectionString, password, temporaryOnly, role);

    /// <summary>The same in another database (see <see cref="CreateFreshInstanceAsync"/>).</summary>
    public static async Task<string> CreateUserAsync(
        string connectionString,
        string password,
        bool temporaryOnly = false,
        GlobalRole role = GlobalRole.Member
    )
    {
        var login = "t" + Guid.NewGuid().ToString("N")[..12];
        var hasher = new BcryptPasswordHasher();
        var now = DateTimeOffset.UtcNow;
        var temporary = temporaryOnly ? password : TemporaryPassword.Generate();
        var created = User.Invite(login, "Test " + login, login + "@example.com", role, temporary, hasher, now);
        if (!created.TryGet(out var user, out _))
            throw new InvalidOperationException("Test user refused.");
        if (!temporaryOnly)
        {
            user.SignIn(temporary, hasher, now);
            if (!user.SetFirstPassword(password, new PasswordPolicy(), hasher, now).TryGet(out _, out _))
                throw new InvalidOperationException("Test password refused.");
        }

        await using var db = CreateDbContext(connectionString);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return login;
    }

    private static WikiDbContext CreateDbContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<WikiDbContext>();
        options.UseWikiDatabase(connectionString);
        return new WikiDbContext(options.Options);
    }

    /// <summary>
    /// A second app instance on its own migrated, empty database - for tests that need the one owner of an instance
    /// (the shared database can hold only one).
    /// </summary>
    public async Task<(WebApplicationFactory<Program> App, string ConnectionString)> CreateFreshInstanceAsync()
    {
        var connectionString = await CreateEmptyDatabaseAsync();
        await using (var db = CreateDbContext(connectionString))
            await db.Database.MigrateAsync();
        return (WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:Wiki", connectionString)), connectionString);
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "index.html"), IndexHtml);

        await using var db = CreateDbContext(ConnectionString);
        await db.Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // read by Program before Build(), so a setting, not ConfigureAppConfiguration
        builder.UseSetting("ConnectionStrings:Wiki", ConnectionString);
        // the test Keycloak speaks plain http
        builder.UseSetting("Oidc:RequireHttpsMetadata", "false");
        builder.UseWebRoot(_webRoot);
        builder.UseEnvironment("Testing");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        Directory.Delete(_webRoot, recursive: true);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
