using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SddWiki.Domain.Specs;

/// <summary>A requirement as written in requirements.md. Hash covers the meaning (title, story, criteria), not the formatting.</summary>
public sealed record ParsedRequirement(string Code, string Title, string? Story, IReadOnlyList<string> Criteria, string Hash);

public sealed record ParsedRequirements(string? Title, IReadOnlyList<ParsedRequirement> Requirements);

/// <summary>A task as written in tasks.md; the owner is a login (without @), checked against accounts later.</summary>
public sealed record ParsedTask(
    string Code,
    string Title,
    SpecTaskStatus Status,
    string? OwnerLogin,
    int? EstimateHours,
    IReadOnlyList<string> Covers,
    string? PullRequest
);

/// <summary>
/// Reads requirements and tasks from Markdown. Written for people, so it forgives: bold, list markers, "R1." or
/// "R1 -", a table or headings for tasks. What it cannot read is simply not a requirement or a task.
/// <code>
/// requirements.md                      tasks.md
/// # Courier route                      ## T5 Offline queue in Room        | ID | Title | Covers | Status | Owner | Estimate | PR |
/// ## R3 Work without network           Covers: R3                         |----|-------|--------|--------|-------|----------|----|
/// As a courier I want … so that …      Status: In progress                | T5 | Queue | R3     | Doing  | @ts   | 16h      | #1 |
/// - R3.1 WHEN …, the system SHALL …    Owner: @tsilva · Estimate: 16h · PR: #141
/// </code>
/// </summary>
public static partial class SpecParser
{
    [GeneratedRegex(@"^##\s+\**(R\d{1,3})\b\**[\s.:\-–—]*(.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex RequirementHeading();

    [GeneratedRegex(@"^##\s+\**(T\d{1,3})\b\**[\s.:\-–—]*(.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex TaskHeading();

    [GeneratedRegex(@"^(?:[-*+]\s+|\d+[.)]\s+)?\**(R\d{1,3}\.\d{1,3})\b\**[\s.:\-–—]*(.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Criterion();

    [GeneratedRegex(@"\bR(\d{1,3})(?:\.\d+)?\b", RegexOptions.CultureInvariant)]
    private static partial Regex RequirementCode();

    [GeneratedRegex(@"^(T\d{1,3})$", RegexOptions.CultureInvariant)]
    private static partial Regex TaskCode();

    [GeneratedRegex(@"^(\d+(?:[.,]\d+)?)\s*(h|hours?|d|days?)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Estimate();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    public static ParsedRequirements Requirements(string content)
    {
        string? title = null;
        var found = new List<ParsedRequirement>();
        Section? current = null;

        foreach (var raw in Body(content))
        {
            var line = raw.Trim();
            if (RequirementHeading().Match(line) is { Success: true } heading)
            {
                Close();
                current = new Section(heading.Groups[1].Value.ToUpperInvariant(), Clean(heading.Groups[2].Value));
                continue;
            }
            if (line.StartsWith("# ", StringComparison.Ordinal) || line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (line.StartsWith("# ", StringComparison.Ordinal))
                    title ??= Clean(line[2..]);
                Close();
                continue;
            }
            if (current is null || line.Length == 0 || line.StartsWith('#'))
                continue;
            if (Criterion().Match(line) is { Success: true } criterion)
                current.Criteria.Add(Clean(criterion.Groups[2].Value));
            else if (current.Criteria.Count == 0 && !line.StartsWith('|') && !line.StartsWith('>'))
                current.Story.Add(Clean(StripLabel(line, "Story")));
        }
        Close();
        return new ParsedRequirements(title, found);

        void Close()
        {
            if (current is null || found.Any(r => r.Code == current.Code))
            {
                current = null;
                return;
            }
            var story = current.Story.Count == 0 ? null : string.Join(' ', current.Story);
            var name = current.Title.Length == 0 ? current.Code : current.Title;
            found.Add(new ParsedRequirement(current.Code, name, story, current.Criteria, Hash(name, story, current.Criteria)));
            current = null;
        }
    }

    public static IReadOnlyList<ParsedTask> Tasks(string content)
    {
        var lines = Body(content).Select(l => l.Trim()).ToList();
        var found = new List<ParsedTask>();
        found.AddRange(FromHeadings(lines));
        foreach (var task in FromTables(lines))
            if (found.All(t => t.Code != task.Code))
                found.Add(task);
        return found;
    }

    private static IEnumerable<ParsedTask> FromHeadings(List<string> lines)
    {
        var seen = new HashSet<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (TaskHeading().Match(lines[i]) is not { Success: true } heading)
                continue;
            var fields = new Dictionary<string, string>();
            for (var j = i + 1; j < lines.Count && !lines[j].StartsWith('#'); j++)
                // "Owner: @tsilva · Estimate: 16h" - several fields on one line are fine
                foreach (var part in lines[j].Split(['·', '|'], StringSplitOptions.TrimEntries))
                    if (Field(part) is { } field)
                        fields.TryAdd(field.Key, field.Value);
            var code = heading.Groups[1].Value.ToUpperInvariant();
            if (seen.Add(code))
                yield return Task(code, heading.Groups[2].Value, fields);
        }
    }

    private static IEnumerable<ParsedTask> FromTables(List<string> lines)
    {
        for (var i = 0; i + 1 < lines.Count; i++)
        {
            if (!lines[i].StartsWith('|') || !lines[i + 1].StartsWith('|') || !lines[i + 1].Contains("---", StringComparison.Ordinal))
                continue;
            var header = Cells(lines[i]).Select(FieldName).ToList();
            var codeColumn = header.FindIndex(h => h == "code");
            if (codeColumn < 0)
                continue;
            for (var r = i + 2; r < lines.Count && lines[r].StartsWith('|'); r++)
            {
                var cells = Cells(lines[r]);
                if (
                    codeColumn >= cells.Count
                    || TaskCode().Match(Clean(cells[codeColumn]).ToUpperInvariant()) is not { Success: true } code
                )
                    continue;
                var fields = new Dictionary<string, string>();
                for (var c = 0; c < header.Count && c < cells.Count; c++)
                    if (header[c] is { } name && name != "code")
                        fields.TryAdd(name, cells[c]);
                yield return Task(code.Value, fields.GetValueOrDefault("title", ""), fields);
            }
            i += 1;
        }
    }

    private static ParsedTask Task(string code, string title, Dictionary<string, string> fields)
    {
        var cleanTitle = Clean(title);
        return new ParsedTask(
            code,
            cleanTitle.Length == 0 ? code : cleanTitle,
            Status(fields.GetValueOrDefault("status")),
            Owner(fields.GetValueOrDefault("owner")),
            Hours(fields.GetValueOrDefault("estimate")),
            RequirementCode()
                .Matches(fields.GetValueOrDefault("covers") ?? "")
                .Select(m => "R" + int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
                .Distinct()
                .ToList(),
            Optional(fields.GetValueOrDefault("pr"))
        );
    }

    /// <summary>"**Covers:** R3, R4" or "- Status: Done" → (covers, "R3, R4"); anything else → null.</summary>
    private static KeyValuePair<string, string>? Field(string line)
    {
        var text = line.TrimStart('-', '*', '+', ' ').Replace("**", "", StringComparison.Ordinal);
        var colon = text.IndexOf(':');
        if (colon <= 0)
            return null;
        return FieldName(text[..colon]) is { } name ? new(name, text[(colon + 1)..].Trim()) : null;
    }

    private static string? FieldName(string label) =>
        Clean(label).ToLowerInvariant() switch
        {
            "id" or "task" or "code" or "#" => "code",
            "title" or "name" or "what" => "title",
            "covers" or "requirements" or "reqs" or "requirement" => "covers",
            "status" or "state" => "status",
            "owner" or "assignee" or "who" => "owner",
            "estimate" or "hours" or "est." or "est" => "estimate",
            "pr" or "pull request" or "pull-request" => "pr",
            _ => null,
        };

    private static SpecTaskStatus Status(string? text) =>
        Clean(text ?? "").ToLowerInvariant().Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal) switch
        {
            "inprogress" or "doing" or "wip" or "started" => SpecTaskStatus.InProgress,
            "review" or "codereview" or "inreview" => SpecTaskStatus.Review,
            "done" or "closed" or "complete" or "completed" or "merged" => SpecTaskStatus.Done,
            _ => SpecTaskStatus.Todo,
        };

    private static string? Owner(string? text) => Optional(text)?.TrimStart('@').ToLowerInvariant();

    private static int? Hours(string? text)
    {
        if (Optional(text) is not { } value || Estimate().Match(value) is not { Success: true } match)
            return null;
        var number = double.Parse(match.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        var days = match.Groups[2].Value.StartsWith('d');
        return (int)Math.Round(days ? number * 8 : number);
    }

    private static string? Optional(string? text) => Clean(text ?? "") is { Length: > 0 } value && value != "-" ? value : null;

    private static List<string> Cells(string row) => row.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToList();

    private static string StripLabel(string line, string label) =>
        line.Replace("**", "", StringComparison.Ordinal) is var plain && plain.StartsWith(label + ":", StringComparison.OrdinalIgnoreCase)
            ? plain[(label.Length + 1)..]
            : line;

    /// <summary>Bold, backticks and extra spaces out: the text people read.</summary>
    private static string Clean(string text) =>
        Spaces().Replace(text.Replace("**", "", StringComparison.Ordinal).Replace("`", "", StringComparison.Ordinal), " ").Trim();

    private static string Hash(string title, string? story, IReadOnlyList<string> criteria)
    {
        var text = string.Join('\n', [title, story ?? "", .. criteria]).ToLowerInvariant();
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];
    }

    /// <summary>The lines after the front matter.</summary>
    private static IEnumerable<string> Body(string content)
    {
        var lines = content.Replace("\r\n", "\n").Split('\n');
        var start = 0;
        if (lines.Length > 1 && lines[0].Trim() == "---")
        {
            var end = Array.FindIndex(lines, 1, l => l.Trim() is "---" or "...");
            if (end > 0)
                start = end + 1;
        }
        return lines.Skip(start);
    }

    private sealed class Section(string code, string title)
    {
        public string Code { get; } = code;
        public string Title { get; } = title;
        public List<string> Story { get; } = [];
        public List<string> Criteria { get; } = [];
    }
}
