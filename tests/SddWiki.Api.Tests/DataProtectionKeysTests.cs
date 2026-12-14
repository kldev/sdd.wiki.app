using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace SddWiki.Api.Tests;

/// <summary>The keys that encrypt the cookie and the stored secrets live in the database, shared by every instance.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class DataProtectionKeysTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Keys_are_stored_in_the_database_and_shared_by_another_instance()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();
        var connectionString = db.Database.GetConnectionString();
        // two app instances (two service providers, two key rings in memory) on one database, like two pods
        await using var first = api.WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:Wiki", connectionString));
        await using var second = api.WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:Wiki", connectionString));
        Assert.Equal(0, await db.DataProtectionKeys.CountAsync(Ct));

        var secret = first.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("a secret");

        var keys = await db.DataProtectionKeys.AsNoTracking().ToListAsync(Ct);
        var key = Assert.Single(keys);
        Assert.StartsWith("key-", key.FriendlyName);
        Assert.StartsWith("<key ", key.Xml);
        Assert.Equal("a secret", second.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Unprotect(secret));
        // the second instance used the stored key instead of making its own
        Assert.Equal(1, await db.DataProtectionKeys.CountAsync(Ct));
    }
}
