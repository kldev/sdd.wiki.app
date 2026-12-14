using System.Text.RegularExpressions;
using SddWiki.Domain.Content;

namespace SddWiki.Domain.Specs;

/// <summary>
/// A spec is a folder <c>…/specs/SPEC-07-courier-route/</c> in a space with three pages: requirements.md, design.md
/// and tasks.md. The folder name gives the key (SPEC-07). Pages elsewhere are not part of any spec.
/// </summary>
public static partial class SpecFiles
{
    public const string Requirements = "requirements.md";
    public const string Design = "design.md";
    public const string Tasks = "tasks.md";

    public static readonly IReadOnlyList<string> All = [Requirements, Design, Tasks];

    [GeneratedRegex(@"^(SPEC-\d{1,4})(?:-[^/]*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FolderName();

    /// <summary>The spec folder of a page, or null when the page is not one of a spec's three files.</summary>
    public static string? FolderOf(string pagePath)
    {
        if (!All.Contains(ContentPath.FileName(pagePath), StringComparer.OrdinalIgnoreCase))
            return null;
        var folder = ContentPath.Parent(pagePath);
        return IsSpecFolder(folder) ? folder : null;
    }

    /// <summary>"specs/SPEC-07-courier-route" (at any depth): the last part is SPEC-NN…, the one above it is "specs".</summary>
    public static bool IsSpecFolder(string folder) =>
        FolderName().IsMatch(ContentPath.FileName(folder))
        && string.Equals(ContentPath.FileName(ContentPath.Parent(folder)), "specs", StringComparison.OrdinalIgnoreCase);

    /// <summary>"specs/SPEC-7-x" → "SPEC-07": two digits at least, upper-case, so keys sort and compare.</summary>
    public static string KeyOf(string folder)
    {
        var code = FolderName().Match(ContentPath.FileName(folder)).Groups[1].Value;
        var number = int.Parse(code[5..], System.Globalization.CultureInfo.InvariantCulture);
        return $"SPEC-{number:00}";
    }

    /// <summary>"specs/SPEC-07-courier-route" → "Courier route": a title until requirements.md has a # heading.</summary>
    public static string TitleFromFolder(string folder)
    {
        var name = ContentPath.FileName(folder);
        var dash = name.IndexOf('-', 5);
        var words = dash < 0 ? "" : name[(dash + 1)..].Replace('-', ' ').Replace('_', ' ').Trim();
        return words.Length == 0 ? KeyOf(folder) : char.ToUpperInvariant(words[0]) + words[1..];
    }
}
