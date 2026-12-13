namespace SddWiki.Domain.Content;

/// <summary>
/// What a page says about itself: title, summary and tags from the YAML header, the title falling back to the first
/// "# " heading and then to the file name. Only the three keys are read; anything else in the header is kept in the
/// content untouched.
/// </summary>
public sealed record FrontMatter(string Title, string? Summary, IReadOnlyList<string> Tags)
{
    public const int TitleMaxLength = 200;
    public const int SummaryMaxLength = 500;
    private const int MaxTags = 20;

    public static FrontMatter Read(string content, string path)
    {
        var lines = content.Replace("\r\n", "\n").Split('\n');
        string? title = null,
            summary = null;
        var tags = new List<string>();
        var bodyStart = 0;

        if (lines.Length > 1 && lines[0].Trim() == "---")
        {
            var end = Array.FindIndex(lines, 1, l => l.Trim() is "---" or "...");
            if (end > 0)
            {
                bodyStart = end + 1;
                string? listKey = null;
                foreach (var line in lines[1..end])
                {
                    if (listKey == "tags" && line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    {
                        tags.Add(Unquote(line.TrimStart()[2..]));
                        continue;
                    }
                    listKey = null;
                    var colon = line.IndexOf(':');
                    if (colon <= 0 || char.IsWhiteSpace(line[0]))
                        continue;
                    var key = line[..colon].Trim().ToLowerInvariant();
                    var value = line[(colon + 1)..].Trim();
                    switch (key)
                    {
                        case "title":
                            title = Unquote(value);
                            break;
                        case "summary":
                            summary = Unquote(value);
                            break;
                        case "tags" when value.StartsWith('[') && value.EndsWith(']'):
                            tags.AddRange(value[1..^1].Split(',').Select(Unquote));
                            break;
                        case "tags" when value.Length == 0:
                            listKey = "tags";
                            break;
                        case "tags":
                            tags.AddRange(value.Split(',').Select(Unquote));
                            break;
                    }
                }
            }
        }

        var heading = lines.Skip(bodyStart).Select(l => l.TrimEnd()).FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal));
        if (title is null && heading is not null)
            title = heading[2..].Trim();
        if (string.IsNullOrWhiteSpace(title))
            title = Path.GetFileNameWithoutExtension(ContentPath.FileName(path));

        return new FrontMatter(
            Cut(title, TitleMaxLength),
            string.IsNullOrWhiteSpace(summary) ? null : Cut(summary, SummaryMaxLength),
            tags.Where(t => t.Length > 0).Select(t => Cut(t.ToLowerInvariant(), 40)).Distinct().Take(MaxTags).ToList()
        );
    }

    private static string Unquote(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length >= 2 && (trimmed[0], trimmed[^1]) is ('"', '"') or ('\'', '\'') ? trimmed[1..^1] : trimmed;
    }

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max];
}
