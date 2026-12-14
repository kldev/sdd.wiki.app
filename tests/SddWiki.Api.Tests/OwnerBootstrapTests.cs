using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence.Accounts;
using SddWiki.Persistence.Security;

namespace SddWiki.Api.Tests;

/// <summary>What the Migrator does after migrations, on a fresh database of its own (the shared one already has accounts).</summary>
[Collection(ApiTestGroup.Name)]
public sealed class OwnerBootstrapTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Starting_password_from_settings_is_used_and_not_printed()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();
        var settings = new OwnerSettings
        {
            Login = "Owner",
            FullName = "Wiki Owner",
            Email = "owner@example.com",
            Password = "install password 2026",
        };

        var issued = await OwnerBootstrap.CreateAsync(db, settings, new PasswordPolicy(), new BcryptPasswordHasher(), Now, Ct);

        Assert.True(issued.TryGet(out var owner, out _));
        Assert.Equal("owner", owner.Login);
        Assert.Null(owner.TemporaryPassword);
        var user = await db.Users.SingleAsync(Ct);
        Assert.Null(user.TemporaryPasswordExpiresAt);
        Assert.IsType<PasswordChangeRequired>(user.SignIn("install password 2026", new BcryptPasswordHasher(), Now).Value);
    }

    [Fact]
    public async Task Development_owner_keeps_the_starting_password_and_signs_in_at_once()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();
        var settings = new OwnerSettings
        {
            Login = "owner",
            FullName = "Wiki Owner",
            Email = "owner@example.com",
            Password = "wiki123",
            MustChangePassword = false,
        };

        var issued = await OwnerBootstrap.CreateAsync(db, settings, new PasswordPolicy(), new BcryptPasswordHasher(), Now, Ct);

        Assert.True(issued.TryGet(out var owner, out _));
        Assert.False(owner.MustChangePassword);
        var user = await db.Users.SingleAsync(Ct);
        Assert.Equal((UserStatus.Active, false, (DateTimeOffset?)Now), (user.Status, user.MustChangePassword, user.PasswordChangedAt));
        Assert.IsType<SignedIn>(user.SignIn("wiki123", new BcryptPasswordHasher(), Now).Value);
    }

    [Fact]
    public async Task Weak_starting_password_is_refused_and_nothing_is_created()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();
        var settings = new OwnerSettings
        {
            Login = "owner",
            FullName = "Wiki Owner",
            Email = "owner@example.com",
            Password = "owner",
        };

        var issued = await OwnerBootstrap.CreateAsync(db, settings, new PasswordPolicy(), new BcryptPasswordHasher(), Now, Ct);

        Assert.False(issued.TryGet(out _, out var failure));
        Assert.Equal(["password.too_short", "password.same_as_login"], failure.Problems.Select(p => p.Code));
        Assert.False(await OwnerBootstrap.HasAccountsAsync(db, Ct));
    }

    [Fact]
    public async Task Without_a_password_a_temporary_one_is_generated()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();
        var settings = new OwnerSettings
        {
            Login = "owner",
            FullName = "Wiki Owner",
            Email = "owner@example.com",
        };

        var issued = await OwnerBootstrap.CreateAsync(db, settings, new PasswordPolicy(), new BcryptPasswordHasher(), Now, Ct);

        Assert.True(issued.TryGet(out var owner, out _));
        Assert.NotNull(owner.TemporaryPassword);
        Assert.Equal(Now.AddHours(72), (await db.Users.SingleAsync(Ct)).TemporaryPasswordExpiresAt);
    }
}
