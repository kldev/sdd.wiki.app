using System.Text;

namespace SddWiki.Domain.Content;

/// <summary>How a version came to be.</summary>
public enum VersionOrigin
{
    Editor,
    Upload,
    Restore,
    BackupRestore,
}

/// <summary>
/// One version of a page with the whole file (immutable: a correction or a restore is a new version). Numbers run
/// from 1 without gaps.
/// </summary>
public sealed class PageVersion
{
    private PageVersion() { } // EF Core

    public Guid PageId { get; private init; }
    public int Number { get; private init; }
    public string Content { get; private init; } = "";
    public string Note { get; private init; } = "";
    public Guid AuthorId { get; private init; }
    public DateTimeOffset CreatedAt { get; private init; }
    public VersionOrigin Origin { get; private init; }
    public int? RestoredFrom { get; private init; }

    internal static PageVersion Create(
        Page page,
        string content,
        string note,
        Guid authorId,
        DateTimeOffset now,
        VersionOrigin origin,
        int? restoredFrom
    ) =>
        new()
        {
            PageId = page.Id,
            Number = page.CurrentVersion,
            Content = content,
            Note = note,
            AuthorId = authorId,
            CreatedAt = now,
            Origin = origin,
            RestoredFrom = restoredFrom,
        };
}

/// <summary>A link from the page's current version to another page (computed at every save; part of the page).</summary>
public sealed class PageLink
{
    private PageLink() { } // EF Core

    public Guid PageId { get; private init; }
    public string TargetSpaceKey { get; private init; } = "";
    public string TargetPath { get; private init; } = "";

    /// <summary>Lower-case path for matching, as page paths are unique without case.</summary>
    public string TargetPathKey { get; private init; } = "";

    internal static PageLink Create(Guid pageId, LinkTarget target) =>
        new()
        {
            PageId = pageId,
            TargetSpaceKey = target.SpaceKey,
            TargetPath = target.Path,
            TargetPathKey = ContentPath.Key(target.Path),
        };
}

/// <summary>The new version, or null when the text did not change.</summary>
public sealed record SaveOutcome(PageVersion? NewVersion);

/// <summary>What a save asks for: the text, the note and the version it was based on.</summary>
public sealed record PageEdit(
    string? Content,
    string? Note,
    Guid AuthorId,
    DateTimeOffset Now,
    VersionOrigin Origin = VersionOrigin.Editor
);

/// <summary>
/// A Markdown page under a path in a space (aggregate root). Every save makes a new version; title, summary, tags and
/// links are read from the content. The id stays when the page is moved, so do all its versions.
/// </summary>
public sealed class Page
{
    public const int MaxContentBytes = 2 * 1024 * 1024;
    public const int NoteMaxLength = 200;

    private readonly List<PageLink> _links = [];

    private Page() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpaceId { get; private init; }
    public string Path { get; private set; } = "";

    /// <summary>Lower-case path: unique among the space's live pages.</summary>
    public string PathKey { get; private set; } = "";

    public string Title { get; private set; } = "";
    public string? Summary { get; private set; }
    public List<string> Tags { get; private set; } = [];
    public int CurrentVersion { get; private set; }

    /// <summary>The text of the newest version (also in its PageVersion): read and searched without a join.</summary>
    public string Content { get; private set; } = "";
    public int Size { get; private set; }
    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid UpdatedById { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }

    public IReadOnlyCollection<PageLink> Links => _links;

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>A new page at version 1. The space key is needed to resolve links written as /key/path.md.</summary>
    public static Result<(Page Page, PageVersion Version)> Create(Guid spaceId, string spaceKey, string? path, PageEdit edit)
    {
        var problems = new List<Problem>();
        var validPath = ContentPath.Page(path);
        if (!validPath.TryGet(out var pagePath, out var pathFailure))
            problems.AddRange(pathFailure.Problems);
        var check = CheckEdit(edit);
        if (!check.TryGet(out var parts, out var editFailure))
            problems.AddRange(editFailure.Problems);
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        var page = new Page
        {
            Id = Guid.CreateVersion7(edit.Now),
            SpaceId = spaceId,
            CreatedAt = edit.Now,
        };
        page.MoveTo(pagePath!); // valid: no problems were found
        return (page, page.Apply(spaceKey, parts.Content, parts.Note, edit, restoredFrom: null));
    }

    /// <summary>
    /// A new version on top of <paramref name="baseVersion"/>. Refused with page.version_conflict when someone saved
    /// in between (nothing is lost: the person compares and saves again). The same text again makes no version.
    /// </summary>
    public Result<SaveOutcome> Save(int baseVersion, string currentContent, string spaceKey, PageEdit edit)
    {
        if (IsDeleted)
            return Fail.NotFound(new Problem("page.not_found", null, "The page was deleted."));
        if (baseVersion != CurrentVersion)
            return VersionConflict(baseVersion);
        if (!CheckEdit(edit).TryGet(out var parts, out var failure))
            return failure;
        if (Normalize(parts.Content) == Normalize(currentContent))
            return new SaveOutcome(null);
        return new SaveOutcome(Apply(spaceKey, parts.Content, parts.Note, edit, restoredFrom: null));
    }

    /// <summary>An older version becomes the newest one again (as a new version that says where it came from).</summary>
    public Result<PageVersion> Restore(PageVersion old, string spaceKey, Guid authorId, DateTimeOffset now)
    {
        if (IsDeleted)
            return Fail.NotFound(new Problem("page.not_found", null, "The page was deleted."));
        if (old.PageId != Id || old.Number >= CurrentVersion)
            return Fail.Conflict(new Problem("page.restore_current", null, "Only an older version can be restored."));
        var edit = new PageEdit(old.Content, $"Restored version {old.Number}", authorId, now, VersionOrigin.Restore);
        return Apply(spaceKey, old.Content, edit.Note!, edit, old.Number);
    }

    public Result<Done> Move(string? newPath)
    {
        if (!ContentPath.Page(newPath, "/newPath").TryGet(out var path, out var failure))
            return failure;
        if (path == Path)
            return Fail.Conflict(new Problem("page.move_same", "/newPath", "The page is already there."));
        MoveTo(path);
        return Done.Value;
    }

    public Result<Done> Delete(DateTimeOffset now)
    {
        if (IsDeleted)
            return Fail.NotFound(new Problem("page.not_found", null, "The page was deleted."));
        DeletedAt = now;
        _links.Clear();
        return Done.Value;
    }

    public static Failure VersionConflict(int baseVersion) =>
        Fail.Conflict(
            new Problem(
                "page.version_conflict",
                "/baseVersion",
                $"Someone saved this page after version {baseVersion}: compare with the newest version and save again."
            )
        );

    private void MoveTo(string path)
    {
        Path = path;
        PathKey = ContentPath.Key(path);
    }

    private PageVersion Apply(string spaceKey, string content, string note, PageEdit edit, int? restoredFrom)
    {
        var front = FrontMatter.Read(content, Path);
        Title = front.Title;
        Summary = front.Summary;
        Tags = [.. front.Tags];
        Size = Encoding.UTF8.GetByteCount(content);
        Content = content;
        CurrentVersion++;
        UpdatedAt = edit.Now;
        UpdatedById = edit.AuthorId;
        _links.Clear();
        _links.AddRange(
            PageLinks
                .Find(content, spaceKey, Path)
                .Where(t => !(t.SpaceKey == spaceKey && ContentPath.Key(t.Path) == PathKey))
                .Select(t => PageLink.Create(Id, t))
        );
        return PageVersion.Create(this, content, note, edit.AuthorId, edit.Now, edit.Origin, restoredFrom);
    }

    private static Result<(string Content, string Note)> CheckEdit(PageEdit edit)
    {
        var problems = new List<Problem>();
        var content = edit.Content ?? "";
        var note = (edit.Note ?? "").Trim();
        if (Encoding.UTF8.GetByteCount(content) > MaxContentBytes)
            problems.Add(new Problem("page.too_large", "/content", "A page is at most 2 MB."));
        if (note.Length is 0 or > NoteMaxLength)
            problems.Add(new Problem("page.note_required", "/note", $"Say what changed: 1-{NoteMaxLength} characters."));
        return problems.Count > 0 ? Fail.Invalid(problems) : (content, note);
    }

    // line endings do not make a new version
    private static string Normalize(string content) => content.Replace("\r\n", "\n");
}
