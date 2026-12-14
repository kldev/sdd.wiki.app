using Microsoft.EntityFrameworkCore;

namespace SddWiki.Persistence.Demo;

/// <summary>
/// Fictional development accounts, all with the password <see cref="Password"/>, active and without "set your own
/// password". Never the owner: that one always comes from the settings. Accounts that already exist (by login) are left
/// as they are, so it can run again. Only the Migrator's Development-only options call this: a known password must
/// never reach a real installation.
/// </summary>
public static class DevelopmentAccounts
{
    /// <summary>The password of every seeded account, for the docs and the console line.</summary>
    public const string Password = "wiki123";

    /// <summary>bcrypt of <see cref="Password"/>, work factor 12 like BcryptPasswordHasher - generated once, verified.</summary>
    private const string PasswordHash = "$2a$12$8V10eIxRMO8seS0E07ojv.Y3fraJU1ugRyNfoFiRDFraWKzHGkygW";

    public sealed record Account(string Login, string FullName, string Email, string Role);

    /// <summary>People of the design (web/src/data/app.ts): an Admin and Members - the owner is not seeded.</summary>
    public static readonly IReadOnlyList<Account> All =
    [
        new("pnair", "Priya Nair", "priya@acme-dev.example", "Admin"),
        new("tsilva", "Tomás Silva", "tomas@acme-dev.example", "Member"),
        new("lfischer", "Lena Fischer", "lena@acme-dev.example", "Member"),
        new("sokafor", "Sam Okafor", "sam@acme-dev.example", "Member"),
    ];

    /// <summary>Inserts the accounts that are missing; returns those added.</summary>
    public static async Task<IReadOnlyList<Account>> SeedAsync(WikiDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var added = new List<Account>();
        foreach (var account in All)
        {
            var rows = await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO wiki.users (id, login, full_name, email, role, status, auth_source, password_hash,
                    password_changed_at, must_change_password, failed_attempts, created_at, roles_reviewed_at)
                VALUES ({Guid.CreateVersion7(now)}, {account.Login}, {account.FullName}, {account.Email}, {account.Role},
                    'Active', 'Local', {PasswordHash}, {now}, false, 0, {now}, {now})
                ON CONFLICT (login) DO NOTHING
                """,
                ct
            );
            if (rows > 0)
                added.Add(account);
        }
        return added;
    }
}
