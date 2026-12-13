using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SddWiki.Persistence;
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
        var builder = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "empty_" + Guid.NewGuid().ToString("N")[..8] };
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {builder.Database}", connection);
            await create.ExecuteNonQueryAsync();
        }
        return WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:Wiki", builder.ConnectionString)).CreateClient();
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "index.html"), IndexHtml);

        var options = new DbContextOptionsBuilder<WikiDbContext>();
        options.UseWikiDatabase(ConnectionString);
        await using var db = new WikiDbContext(options.Options);
        await db.Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // read by Program before Build(), so a setting, not ConfigureAppConfiguration
        builder.UseSetting("ConnectionStrings:Wiki", ConnectionString);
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
