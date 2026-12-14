using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;

namespace SddWiki.Persistence.Demo;

/// <summary>
/// Demo content for development: the IT department wiki (<see cref="ItWiki"/>, space IT) and three project specs
/// (<see cref="ProjectSpecs"/>, space PRJ). Pages go in through the domain like pages saved in the editor, so paths
/// are checked and links, search and specs work. A space, page or spec that is already there is left as it is, so it
/// can run again. Needs <see cref="DevelopmentAccounts"/> and the instance owner (the Migrator's owner step). Only the
/// Migrator's Development-only option calls this.
/// </summary>
public static class DemoContent
{
    public static async Task<IReadOnlyList<DemoSeedReport>> SeedAsync(WikiDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var logins = DevelopmentAccounts.All.Select(a => a.Login).ToList();
        var people = await db.Users.Where(u => logins.Contains(u.Login)).ToDictionaryAsync(u => u.Login, u => u.Id, ct);
        var missing = logins.Where(l => !people.ContainsKey(l)).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException(
                $"Demo content needs the development accounts first; missing: {string.Join(", ", missing)}."
            );
        var owner = await db.Users.Where(u => u.Role == GlobalRole.Owner).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Demo content needs the instance owner first (the Migrator's owner step).");

        return [await ItWiki.SeedAsync(db, people, now, ct), await ProjectSpecs.SeedAsync(db, people, owner, now, ct)];
    }
}
