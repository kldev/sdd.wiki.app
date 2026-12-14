using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SddWiki.Persistence;

namespace SddWiki.Migrator;

/// <summary>
/// Development accounts: `dotnet run --project src/SddWiki.Migrator -- --seed`. Inserts fictional people, all with the
/// password wiki123, active and without "set your own password". Accounts that already exist (by login) are left as
/// they are, so it can run again. Refused outside the Development environment: a known password must never reach a
/// real installation.
/// </summary>
internal static class SeedCommand
{
    public const string Option = "--seed";

    /// <summary>The password of every seeded account, for the docs and the console line.</summary>
    public const string Password = "wiki123";

    /// <summary>bcrypt of <see cref="Password"/>, work factor 12 like BcryptPasswordHasher - generated once, verified.</summary>
    private const string PasswordHash = "$2a$12$8V10eIxRMO8seS0E07ojv.Y3fraJU1ugRyNfoFiRDFraWKzHGkygW";

    private sealed record Account(string Login, string FullName, string Email, string Role);

    // the people of the design (web/src/data/app.ts); the owner only when the instance has none yet
    private static readonly Account[] Accounts =
    [
        new("amorgan", "Alex Morgan", "alex@acme-dev.example", "Owner"),
        new("pnair", "Priya Nair", "priya@acme-dev.example", "Admin"),
        new("tsilva", "Tomás Silva", "tomas@acme-dev.example", "Member"),
        new("lfischer", "Lena Fischer", "lena@acme-dev.example", "Member"),
        new("sokafor", "Sam Okafor", "sam@acme-dev.example", "Member"),
    ];

    public static async Task<int> RunAsync(WikiDbContext db, IHostEnvironment environment, ILogger log, CancellationToken ct)
    {
        if (!environment.IsDevelopment())
        {
            log.SeedRefused(environment.EnvironmentName);
            return 3;
        }

        var now = DateTimeOffset.UtcNow;
        var hasOwner = await db.Users.AnyAsync(u => u.Role == Domain.Accounts.GlobalRole.Owner, ct);
        var added = new List<Account>();
        foreach (var account in Accounts.Where(a => a.Role != "Owner" || !hasOwner))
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

        Console.WriteLine();
        if (added.Count == 0)
            Console.WriteLine("  Seed: every account is already there, nothing added.");
        else
        {
            Console.WriteLine($"  Seed: {added.Count} account(s) added, password for each: {Password}");
            foreach (var a in added)
                Console.WriteLine($"    {a.Login, -10} {a.Role, -7} {a.FullName}");
        }
        Console.WriteLine();
        return 0;
    }
}
