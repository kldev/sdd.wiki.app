using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SddWiki.Persistence;
using SddWiki.Persistence.Demo;

namespace SddWiki.Migrator;

/// <summary>
/// Development data, refused outside the Development environment (a known password must never reach a real
/// installation):
/// <list type="bullet">
/// <item>`--seed` - the development accounts (<see cref="DevelopmentAccounts"/>), password wiki123;</item>
/// <item>`--seed-demo` - the accounts and the demo content (<see cref="DemoContent"/>): the IT department wiki and
/// three project specs.</item>
/// </list>
/// Both run after the owner step and can run again: what is already there is left as it is.
/// </summary>
internal static class SeedCommand
{
    public const string Option = "--seed";
    public const string DemoOption = "--seed-demo";

    public static async Task<int> RunAsync(WikiDbContext db, IHostEnvironment environment, bool demo, ILogger log, CancellationToken ct)
    {
        if (!environment.IsDevelopment())
        {
            log.SeedRefused(demo ? DemoOption : Option, environment.EnvironmentName);
            return 3;
        }

        var now = DateTimeOffset.UtcNow;
        var added = await DevelopmentAccounts.SeedAsync(db, now, ct);
        Console.WriteLine();
        if (added.Count == 0)
            Console.WriteLine("  Seed: every development account is already there, nothing added.");
        else
        {
            Console.WriteLine($"  Seed: {added.Count} account(s) added, password for each: {DevelopmentAccounts.Password}");
            foreach (var a in added)
                Console.WriteLine($"    {a.Login, -10} {a.Role, -7} {a.FullName}");
        }

        if (demo)
        {
            foreach (var report in await DemoContent.SeedAsync(db, now, ct))
            {
                Console.WriteLine();
                Console.WriteLine(
                    report.SpaceCreated ? $"  Demo: space {report.SpaceKey} created." : $"  Demo: space {report.SpaceKey} is already there."
                );
                Console.WriteLine($"  Demo: {report.Added.Count} page(s) added, {report.Skipped.Count} already there.");
                foreach (var path in report.Added)
                    Console.WriteLine($"    + {path}");
                if (report.SpecsAdded.Count > 0)
                    Console.WriteLine($"  Demo: specs {string.Join(", ", report.SpecsAdded)} with their phases and approvals.");
            }
        }
        Console.WriteLine();
        return 0;
    }
}
