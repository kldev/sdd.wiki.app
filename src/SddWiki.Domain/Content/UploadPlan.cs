namespace SddWiki.Domain.Content;

/// <summary>What happens to one uploaded file.</summary>
public enum UploadDecision
{
    /// <summary>A new page.</summary>
    New,

    /// <summary>A new version of the page already at that path (the old text stays in its history).</summary>
    Replace,

    /// <summary>The existing page stays; the file becomes a new page named name-2.md (or -3, ...).</summary>
    KeepBoth,

    /// <summary>The file is left out.</summary>
    Skip,

    /// <summary>The file cannot be a page (not .md, over 2 MB, a bad name, twice in one upload).</summary>
    Rejected,
}

/// <summary>An uploaded file as the plan sees it: its path relative to the target folder and its size.</summary>
public sealed record UploadFile(string? RelativePath, long Size);

/// <summary>A page already in the space: the plan only needs where it is and which version it has.</summary>
public sealed record ExistingPage(Guid Id, string Path, int Version);

/// <summary>One line of the plan. TargetPath is where the page will be; for Rejected it is the best guess or the name sent.</summary>
public sealed record UploadItem(
    string SourcePath,
    string TargetPath,
    UploadDecision Decision,
    string? RejectedBecause,
    Guid? ExistingPageId,
    int? ExistingVersion
);

/// <summary>
/// The plan for an upload of files or a whole folder, computed from the space as it is now: shown before the upload
/// and computed again when it is confirmed (it is never stored). A file at a free path is New; at a taken path the
/// person's choice applies (Replace when they did not choose; nothing is lost, the old text stays in the history).
/// </summary>
public static class UploadPlan
{
    private const int MaxFiles = 1000;

    public static Result<IReadOnlyList<UploadItem>> Make(
        string? targetFolder,
        IReadOnlyList<UploadFile> files,
        IReadOnlyCollection<ExistingPage> existing,
        IReadOnlyDictionary<string, UploadDecision>? choices = null
    )
    {
        if (files.Count == 0)
            return Fail.Invalid(new Problem("upload.empty", "/files", "Choose at least one file."));
        if (files.Count > MaxFiles)
            return Fail.Invalid(new Problem("upload.too_many", "/files", $"At most {MaxFiles} files in one upload."));

        var folder = ContentPath.Normalize(targetFolder);
        if (folder.Length > 0 && !ContentPath.Folder(folder, "/folder").TryGet(out folder, out var failure))
            return failure;

        var byKey = existing.ToDictionary(p => ContentPath.Key(p.Path));
        var taken = new HashSet<string>(byKey.Keys);
        var seen = new HashSet<string>();
        var items = new List<UploadItem>(files.Count);
        foreach (var file in files)
        {
            var source = ContentPath.Normalize(file.RelativePath);
            var path = folder.Length == 0 ? source : $"{folder}/{source}";

            if (Reject(path, file.Size) is { } reason)
            {
                items.Add(new UploadItem(source, path, UploadDecision.Rejected, reason, null, null));
                continue;
            }
            var key = ContentPath.Key(path);
            if (!seen.Add(key))
            {
                items.Add(new UploadItem(source, path, UploadDecision.Rejected, "The same file is twice in this upload.", null, null));
                continue;
            }
            if (!byKey.TryGetValue(key, out var page))
            {
                taken.Add(key);
                items.Add(new UploadItem(source, path, UploadDecision.New, null, null, null));
                continue;
            }

            var choice = choices is not null && choices.TryGetValue(source, out var chosen) ? chosen : UploadDecision.Replace;
            items.Add(
                choice switch
                {
                    UploadDecision.Skip => new UploadItem(source, page.Path, UploadDecision.Skip, null, page.Id, page.Version),
                    UploadDecision.KeepBoth => new UploadItem(
                        source,
                        FreeName(path, taken),
                        UploadDecision.KeepBoth,
                        null,
                        page.Id,
                        page.Version
                    ),
                    _ => new UploadItem(source, page.Path, UploadDecision.Replace, null, page.Id, page.Version),
                }
            );
        }
        return items;
    }

    private static string? Reject(string path, long size)
    {
        if (!path.EndsWith(ContentPath.PageExtension, StringComparison.OrdinalIgnoreCase))
            return "Only .md files become pages.";
        if (size > Page.MaxContentBytes)
            return "A page is at most 2 MB.";
        return ContentPath.Page(path).TryGet(out _, out var failure) ? null : failure.Problems[0].Detail;
    }

    /// <summary>name-2.md, name-3.md, ... the first one nobody uses (pages or this upload); it takes it.</summary>
    private static string FreeName(string path, HashSet<string> taken)
    {
        var stem = path[..^ContentPath.PageExtension.Length];
        for (var n = 2; ; n++)
        {
            var candidate = $"{stem}-{n}{ContentPath.PageExtension}";
            if (taken.Add(ContentPath.Key(candidate)))
                return candidate;
        }
    }
}
