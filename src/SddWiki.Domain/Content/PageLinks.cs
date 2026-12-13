using System.Text.RegularExpressions;

namespace SddWiki.Domain.Content;

/// <summary>A link from a page to another page: the target space key and the path inside it.</summary>
public sealed record LinkTarget(string SpaceKey, string Path);

/// <summary>
/// Links to other pages found in Markdown: [text](design.md), [text](../decisions/0003.md) relative to the page,
/// [text](/hb/kubernetes/probes.md) with a space key. Web links, anchors and links to non-.md files are not pages.
/// </summary>
public static partial class PageLinks
{
    [GeneratedRegex(@"\[[^\]]*\]\(\s*<?([^)\s>]+)>?(?:\s+""[^""]*"")?\s*\)")]
    private static partial Regex LinkPattern();

    public static IReadOnlyList<LinkTarget> Find(string content, string spaceKey, string pagePath)
    {
        var found = new List<LinkTarget>();
        foreach (Match match in LinkPattern().Matches(content))
        {
            var href = match.Groups[1].Value;
            if (href.Contains("://", StringComparison.Ordinal) || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                continue;
            href = Uri.UnescapeDataString(href.Split('#', 2)[0].Split('?', 2)[0]);
            if (!href.EndsWith(ContentPath.PageExtension, StringComparison.OrdinalIgnoreCase))
                continue;
            if (Resolve(href, spaceKey, pagePath) is { } target && !found.Contains(target))
                found.Add(target);
        }
        return found;
    }

    private static LinkTarget? Resolve(string href, string spaceKey, string pagePath)
    {
        string key;
        var parts = new List<string>();
        if (href.StartsWith('/'))
        {
            var segments = href.TrimStart('/').Split('/');
            if (segments.Length < 2)
                return null;
            key = segments[0].ToUpperInvariant();
            href = string.Join('/', segments[1..]);
        }
        else
        {
            key = spaceKey;
            var folder = ContentPath.Parent(pagePath);
            if (folder.Length > 0)
                parts.AddRange(folder.Split('/'));
        }

        foreach (var segment in href.Split('/'))
        {
            if (segment is "" or ".")
                continue;
            if (segment == "..")
            {
                if (parts.Count == 0)
                    return null; // climbs out of the space
                parts.RemoveAt(parts.Count - 1);
                continue;
            }
            parts.Add(segment);
        }
        var path = string.Join('/', parts);
        return ContentPath.Page(path).TryGet(out var valid, out _) ? new LinkTarget(key, valid) : null;
    }
}
