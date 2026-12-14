using Microsoft.EntityFrameworkCore;
using SddWiki.Domain;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;

namespace SddWiki.Persistence.Demo;

/// <summary>What one run of the demo seed did in one space.</summary>
public sealed record DemoSeedReport(
    string SpaceKey,
    bool SpaceCreated,
    IReadOnlyList<string> Added,
    IReadOnlyList<string> Skipped,
    IReadOnlyList<string> SpecsAdded
);

/// <summary>A page of the demo: its path, who wrote it and the note of its first version.</summary>
internal sealed record DemoPage(string Path, string Author, string Note);

/// <summary>Shared steps of the demo seed: spaces, pages through the domain, embedded Markdown.</summary>
internal static class DemoSeed
{
    /// <summary>The space by key, created when missing; members that are missing are added with their role.</summary>
    public static async Task<(Space Space, bool Created)> EnsureSpaceAsync(
        WikiDbContext db,
        string key,
        string name,
        string description,
        Guid creatorId,
        IEnumerable<(Guid UserId, SpaceRole Role)> members,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var space = await db.Spaces.Include(s => s.Members).SingleOrDefaultAsync(s => s.Key == key, ct);
        var created = space is null;
        if (space is null)
        {
            space = Space.Create(key, name, description, SpaceVisibility.Everyone, creatorId, now).OrThrow($"space {key}");
            db.Spaces.Add(space);
        }
        foreach (var (userId, role) in members)
            if (space.Members.All(m => m.UserId != userId))
                space.SetMember(userId, role, creatorId, now).OrThrow($"member of {key}");
        return (space, created);
    }

    /// <summary>Path keys of the pages the space already has (deleted ones do not count).</summary>
    public static async Task<HashSet<string>> TakenPathsAsync(WikiDbContext db, Guid spaceId, CancellationToken ct) =>
        (await db.Pages.Where(p => p.SpaceId == spaceId && p.DeletedAt == null).Select(p => p.PathKey).ToListAsync(ct)).ToHashSet();

    /// <summary>A new page at version 1, as if saved in the editor.</summary>
    public static Page AddPage(WikiDbContext db, Space space, string path, string content, Guid authorId, string note, DateTimeOffset at)
    {
        var (page, version) = Page.Create(space.Id, space.Key, path, new PageEdit(content, note, authorId, at)).OrThrow(path);
        db.Pages.Add(page);
        db.PageVersions.Add(version);
        return page;
    }

    /// <summary>Embedded files under the prefix (demo/it/, demo/prj/), keyed by the path after it.</summary>
    public static Dictionary<string, string> ReadResources(string prefix)
    {
        var assembly = typeof(DemoSeed).Assembly;
        var contents = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames())
        {
            // on Windows the folder part of the name comes with backslashes
            var path = name.Replace('\\', '/');
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            contents[path[prefix.Length..]] = reader.ReadToEnd().ReplaceLineEndings("\n");
        }
        return contents;
    }

    public static string Content(this Dictionary<string, string> contents, string path) =>
        contents.TryGetValue(path, out var text)
            ? text
            : throw new InvalidOperationException($"Demo file missing from the assembly: {path}.");

    public static T OrThrow<T>(this Result<T> result, string what)
        where T : notnull =>
        result.TryGet(out var value, out var failure)
            ? value
            : throw new InvalidOperationException(
                $"Demo {what} refused: {string.Join("; ", failure.Problems.Select(p => $"{p.Code} {p.Detail}"))}"
            );
}
