using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;

namespace SddWiki.Persistence.Demo;

/// <summary>
/// The wiki of an internal IT department (space IT): C# and .NET, Kubernetes, Helm, requests and limits, pod examples
/// per runtime, PostgreSQL, PgBouncer, row-level security, SQL joins, a TanStack Start starter and the architecture of an
/// application group (careers site and ATS, events, one PostgreSQL server) with Mermaid diagrams. Markdown files in
/// Demo/It, embedded as demo/it/&lt;path&gt;.
/// </summary>
public static class ItWiki
{
    public const string SpaceKey = "IT";
    private const string SpaceName = "IT department";
    private const string SpaceDescription =
        "How the internal IT department builds and runs software: .NET, Kubernetes, Helm, PostgreSQL and the front-end starter.";

    private static readonly DemoPage[] Pages =
    [
        new("index.md", "pnair", "Space overview"),
        new("wiki-features.md", "pnair", "A test page of everything the wiki draws"),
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
        new("architecture/index.md", "pnair", "Application group architecture"),
        new("architecture/ats-and-careers.md", "tsilva", "Careers site and ATS: two projects, one event"),
        new("architecture/events.md", "tsilva", "Events between applications: outbox and RabbitMQ"),
        new("architecture/postgresql-one-server.md", "lfischer", "One PostgreSQL server, separate databases"),
    ];

    /// <summary>The page paths the seed writes, for tests and the console.</summary>
    public static IReadOnlyList<string> PagePaths => [.. Pages.Select(p => p.Path)];

    internal static async Task<DemoSeedReport> SeedAsync(
        WikiDbContext db,
        IReadOnlyDictionary<string, Guid> people,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        (Guid, SpaceRole)[] members =
        [
            (people["tsilva"], SpaceRole.Editor),
            (people["lfischer"], SpaceRole.Editor),
            (people["sokafor"], SpaceRole.Reader),
        ];
        var (space, created) = await DemoSeed.EnsureSpaceAsync(
            db,
            SpaceKey,
            SpaceName,
            SpaceDescription,
            people["pnair"],
            members,
            now,
            ct
        );

        var taken = await DemoSeed.TakenPathsAsync(db, space.Id, ct);
        var contents = DemoSeed.ReadResources("demo/it/");
        var added = new List<string>();
        var skipped = new List<string>();
        foreach (var page in Pages)
        {
            if (taken.Contains(ContentPath.Key(page.Path)))
            {
                skipped.Add(page.Path);
                continue;
            }
            DemoSeed.AddPage(db, space, page.Path, contents.Content(page.Path), people[page.Author], page.Note, now);
            added.Add(page.Path);
        }

        await db.SaveChangesAsync(ct);
        return new DemoSeedReport(space.Key, created, added, skipped, []);
    }
}
