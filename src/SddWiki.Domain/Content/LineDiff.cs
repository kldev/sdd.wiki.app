namespace SddWiki.Domain.Content;

public enum DiffKind
{
    Same,
    Removed,
    Added,
}

public sealed record DiffLine(DiffKind Kind, string Text);

/// <summary>
/// Line-by-line comparison of two versions (computed when read, never stored). The common start and end are cut off
/// first; a middle too big for the comparison table is shown as removed-then-added.
/// </summary>
public static class LineDiff
{
    private const long MaxCells = 4_000_000;

    public static IReadOnlyList<DiffLine> Compare(string before, string after)
    {
        var a = Lines(before);
        var b = Lines(after);
        var start = 0;
        while (start < a.Length && start < b.Length && a[start] == b[start])
            start++;
        var endA = a.Length;
        var endB = b.Length;
        while (endA > start && endB > start && a[endA - 1] == b[endB - 1])
        {
            endA--;
            endB--;
        }

        var result = a[..start].Select(l => new DiffLine(DiffKind.Same, l)).ToList();
        result.AddRange(Middle(a[start..endA], b[start..endB]));
        result.AddRange(a[endA..].Select(l => new DiffLine(DiffKind.Same, l)));
        return result;
    }

    private static IEnumerable<DiffLine> Middle(string[] a, string[] b)
    {
        if ((long)a.Length * b.Length > MaxCells)
            return a.Select(l => new DiffLine(DiffKind.Removed, l)).Concat(b.Select(l => new DiffLine(DiffKind.Added, l)));

        // longest common subsequence from the end, then walk forward
        var lcs = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        for (var j = b.Length - 1; j >= 0; j--)
            lcs[i, j] = a[i] == b[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        var lines = new List<DiffLine>();
        int x = 0,
            y = 0;
        while (x < a.Length && y < b.Length)
        {
            if (a[x] == b[y])
            {
                lines.Add(new DiffLine(DiffKind.Same, a[x++]));
                y++;
            }
            else if (lcs[x + 1, y] >= lcs[x, y + 1])
                lines.Add(new DiffLine(DiffKind.Removed, a[x++]));
            else
                lines.Add(new DiffLine(DiffKind.Added, b[y++]));
        }
        lines.AddRange(a[x..].Select(l => new DiffLine(DiffKind.Removed, l)));
        lines.AddRange(b[y..].Select(l => new DiffLine(DiffKind.Added, l)));
        return lines;
    }

    private static string[] Lines(string text) => text.Length == 0 ? [] : text.Replace("\r\n", "\n").Split('\n');
}
