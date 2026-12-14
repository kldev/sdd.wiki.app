using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;

namespace SddWiki.Persistence.Demo;

/// <summary>What one run of the demo seed did.</summary>
public sealed record DemoSeedReport(string SpaceKey, bool SpaceCreated, IReadOnlyList<string> Added, IReadOnlyList<string> Skipped);

/// <summary>
/// Demo content for development: the wiki of an internal IT department (space IT) - C# and .NET, Kubernetes, Helm,
/// requests and limits, pod examples per runtime, PostgreSQL, PgBouncer, row-level security, SQL joins and a TanStack
/// Start starter. The pages are Markdown files embedded
/// in this assembly (Demo/It) and go in through the domain like pages saved in the editor, so paths are checked and
/// links and search work. A space or page that is already there (by key, by path) is left as it is, so it can run
/// again. Needs <see cref="DevelopmentAccounts"/> as authors and members. Only the Migrator's Development-only
/// option calls this.
/// </summary>
public static class DemoContent
{
    public const string SpaceKey = "IT";
    private const string SpaceName = "IT department";
    private const string SpaceDescription =
        "How the internal IT department builds and runs software: .NET, Kubernetes, Helm and the front-end starter.";

    private const string ResourcePrefix = "demo/it/";

    private sealed record DemoPage(string Path, string Author, string Note);

    // the creator becomes the space Admin; the others get the roles below
    private const string Creator = "pnair";

    private static readonly (string Login, SpaceRole Role)[] Members =
    [
        ("tsilva", SpaceRole.Editor),
        ("lfischer", SpaceRole.Editor),
        ("sokafor", SpaceRole.Reader),
    ];

    private static readonly DemoPage[] Pages =
    [
        new("index.md", "pnair", "Space overview"),
        new("dotnet/csharp-conventions.md", "tsilva", "Team C# conventions"),
        new("dotnet/dotnet-10-and-11.md", "tsilva", ".NET 10 and 11: which one and how to move"),
        new("kubernetes/basics.md", "lfischer", "Kubernetes basics for developers"),
        new("kubernetes/helm-charts.md", "lfischer", "Helm chart layout and values per environment"),
        new("kubernetes/requests-and-limits.md", "lfischer", "How we set requests and limits"),
        new("kubernetes/pod-examples/index.md", "lfischer", "Pod examples per runtime"),
        new("kubernetes/pod-examples/dotnet.md", "tsilva", "Pod example: .NET API"),
        new("kubernetes/pod-examples/java.md", "lfischer", "Pod example: Java (JVM)"),
        new("kubernetes/pod-examples/nodejs.md", "pnair", "Pod example: Node.js"),
        new("kubernetes/pod-examples/worker.md", "tsilva", "Pod example: queue worker"),
        new("database/postgresql.md", "tsilva", "PostgreSQL conventions"),
        new("database/pgbouncer.md", "lfischer", "PgBouncer: pool modes and configuration"),
        new("database/row-level-security.md", "tsilva", "Row-level security for tenants"),
        new("database/sql-joins.md", "pnair", "SQL joins with examples"),
        new("frontend/tanstack-start-ssr.md", "pnair", "React + TanStack Start (SSR) starter"),
    ];

    /// <summary>The page paths the seed writes, for tests and the console.</summary>
    public static IReadOnlyList<string> PagePaths => [.. Pages.Select(p => p.Path)];

    public static async Task<DemoSeedReport> SeedAsync(WikiDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var logins = Pages.Select(p => p.Author).Concat(Members.Select(m => m.Login)).Append(Creator).Distinct().ToList();
        var people = await db.Users.Where(u => logins.Contains(u.Login)).ToDictionaryAsync(u => u.Login, u => u.Id, ct);
        var missing = logins.Where(l => !people.ContainsKey(l)).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException(
                $"Demo content needs the development accounts first; missing: {string.Join(", ", missing)}."
            );

        var space = await db.Spaces.Include(s => s.Members).SingleOrDefaultAsync(s => s.Key == SpaceKey, ct);
        var spaceCreated = space is null;
        if (space is null)
        {
            space = Space.Create(SpaceKey, SpaceName, SpaceDescription, SpaceVisibility.Everyone, people[Creator], now).OrThrow("space");
            db.Spaces.Add(space);
        }
        foreach (var (login, role) in Members)
            if (space.Members.All(m => m.UserId != people[login]))
                space.SetMember(people[login], role, people[Creator], now).OrThrow($"member {login}");

        var taken = (
            await db.Pages.Where(p => p.SpaceId == space.Id && p.DeletedAt == null).Select(p => p.PathKey).ToListAsync(ct)
        ).ToHashSet();
        var added = new List<string>();
        var skipped = new List<string>();
        var contents = ReadContents();
        foreach (var page in Pages)
        {
            if (taken.Contains(ContentPath.Key(page.Path)))
            {
                skipped.Add(page.Path);
                continue;
            }
            var edit = new PageEdit(contents[page.Path], page.Note, people[page.Author], now);
            var (created, version) = Page.Create(space.Id, space.Key, page.Path, edit).OrThrow(page.Path);
            db.Pages.Add(created);
            db.PageVersions.Add(version);
            added.Add(page.Path);
        }

        await db.SaveChangesAsync(ct);
        return new DemoSeedReport(space.Key, spaceCreated, added, skipped);
    }

    // embedded as demo/it/<path>; on Windows the folder part comes with backslashes
    private static Dictionary<string, string> ReadContents()
    {
        var assembly = typeof(DemoContent).Assembly;
        var contents = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames())
        {
            var path = name.Replace('\\', '/');
            if (!path.StartsWith(ResourcePrefix, StringComparison.Ordinal))
                continue;
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            contents[path[ResourcePrefix.Length..]] = reader.ReadToEnd().ReplaceLineEndings("\n");
        }
        var absent = Pages.Where(p => !contents.ContainsKey(p.Path)).Select(p => p.Path).ToList();
        if (absent.Count > 0)
            throw new InvalidOperationException($"Demo pages missing from the assembly: {string.Join(", ", absent)}.");
        return contents;
    }

    private static T OrThrow<T>(this Domain.Result<T> result, string what)
        where T : notnull =>
        result.TryGet(out var value, out var failure)
            ? value
            : throw new InvalidOperationException(
                $"Demo {what} refused: {string.Join("; ", failure.Problems.Select(p => $"{p.Code} {p.Detail}"))}"
            );
}
