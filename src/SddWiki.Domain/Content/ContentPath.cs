using System.Text.RegularExpressions;

namespace SddWiki.Domain.Content;

/// <summary>
/// Paths inside a space, without the space key: "specs/SPEC-07-courier-route/design.md". Segments are letters,
/// digits, ".", "-" and "_"; a page ends with ".md". Paths keep their case, but two paths differing only in case are
/// the same file (a zip on Windows could not hold both), so uniqueness uses <see cref="Key"/>.
/// </summary>
public static partial class ContentPath
{
    public const int MaxLength = 300;
    private const int MaxDepth = 12;
    public const string PageExtension = ".md";

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$")]
    private static partial Regex SegmentPattern();

    public static string Key(string path) => path.ToLowerInvariant();

    public static string Normalize(string? path) => (path ?? "").Trim().Replace('\\', '/').Trim('/');

    public static Result<string> Page(string? path, string field = "/path") =>
        Check(path, field)
            .Then<string>(p =>
                p.EndsWith(PageExtension, StringComparison.Ordinal) && !p.EndsWith("/.md", StringComparison.Ordinal) && p != PageExtension
                    ? p
                    : Fail.Invalid(new Problem("page.path_not_md", field, "A page path ends with .md, e.g. notes/meeting.md."))
            );

    public static Result<string> Folder(string? path, string field = "/path") =>
        Check(path, field)
            .Then<string>(p =>
                p.EndsWith(PageExtension, StringComparison.OrdinalIgnoreCase)
                    ? Fail.Invalid(new Problem("folder.path_invalid", field, "A folder name cannot end with .md."))
                    : p
            );

    /// <summary>The folder a path is in ("" for the space root).</summary>
    public static string Parent(string path) => path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : "";

    public static string FileName(string path) => path[(path.LastIndexOf('/') + 1)..];

    /// <summary>True when <paramref name="path"/> is inside <paramref name="folder"/> (any depth); "" is the root.</summary>
    public static bool IsUnder(string path, string folder) =>
        folder.Length == 0 || Key(path).StartsWith(Key(folder) + "/", StringComparison.Ordinal);

    private static Result<string> Check(string? path, string field)
    {
        var normalized = Normalize(path);
        var segments = normalized.Split('/');
        var valid =
            normalized.Length is > 0 and <= MaxLength
            && segments.Length <= MaxDepth
            && segments.All(s => SegmentPattern().IsMatch(s) && s is not ("." or ".."));
        return valid
            ? normalized
            : Fail.Invalid(
                new Problem(
                    "page.path_invalid",
                    field,
                    $"Path: folders and a file name of letters, digits, '.', '-', '_' separated by '/', at most {MaxLength} characters."
                )
            );
    }
}
