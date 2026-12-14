using System.Globalization;
using System.Text;

namespace SddWiki.Domain.Specs;

/// <summary>The three files of an export: what goes to a repo or to an agent. Nothing reads them back.</summary>
public sealed record SpecExport(string Requirements, string Design, string Tasks)
{
    public const string RequirementsFile = "requirements.md";
    public const string DesignFile = "design.md";
    public const string TasksFile = "tasks.md";

    public static IReadOnlyList<string> FileNames { get; } = [RequirementsFile, DesignFile, TasksFile];

    public string? File(string name) =>
        name.ToLowerInvariant() switch
        {
            RequirementsFile => Requirements,
            DesignFile => Design,
            TasksFile => Tasks,
            _ => null,
        };
}

/// <summary>
/// A spec as Markdown, in the format the file-based specs used: front matter, then <c>## R3 Title</c> with the story
/// and <c>- R3.1 …</c> criteria; the design as written; the tasks as a table.
/// </summary>
public static class SpecMarkdown
{
    /// <param name="loginOf">The login of a person (task owners), null when unknown.</param>
    public static SpecExport Export(Spec spec, string spaceKey, Func<Guid, string?> loginOf, DateTimeOffset exportedAt) =>
        new(Requirements(spec, spaceKey, exportedAt), Design(spec, spaceKey, exportedAt), Tasks(spec, spaceKey, loginOf, exportedAt));

    private static string Requirements(Spec spec, string spaceKey, DateTimeOffset at)
    {
        var text = FrontMatter(spec, spaceKey, "requirements", at);
        if (spec.Summary is { } summary)
            text.Append(summary).Append("\n\n");
        foreach (var requirement in spec.Requirements.OrderBy(r => r.Position))
        {
            text.Append("## ").Append(requirement.Code).Append(' ').Append(OneLine(requirement.Title)).Append("\n\n");
            if (requirement.Story is { } story)
                text.Append(story.ReplaceLineEndings("\n")).Append("\n\n");
            foreach (var criterion in requirement.Criteria.OrderBy(c => c.Position))
                text.Append("- ")
                    .Append(requirement.Code)
                    .Append('.')
                    .Append(criterion.Number.ToString(CultureInfo.InvariantCulture))
                    .Append(' ')
                    .Append(OneLine(criterion.Text))
                    .Append('\n');
            if (requirement.Criteria.Count > 0)
                text.Append('\n');
        }
        return Trimmed(text);
    }

    private static string Design(Spec spec, string spaceKey, DateTimeOffset at)
    {
        var text = FrontMatter(spec, spaceKey, "design", at);
        text.Append((spec.DesignBody ?? "").ReplaceLineEndings("\n").Trim());
        return Trimmed(text);
    }

    private static string Tasks(Spec spec, string spaceKey, Func<Guid, string?> loginOf, DateTimeOffset at)
    {
        var text = FrontMatter(spec, spaceKey, "tasks", at);
        text.Append("| ID | Title | Covers | Status | Owner | Estimate | PR |\n");
        text.Append("|----|-------|--------|--------|-------|----------|----|\n");
        foreach (var task in spec.Tasks.OrderBy(t => t.Status).ThenBy(t => t.Position))
        {
            var covers = spec.CoversOf(task);
            var owner = task.AssigneeId is { } id && loginOf(id) is { } login ? "@" + login : "-";
            text.Append("| ")
                .Append(task.Code)
                .Append(" | ")
                .Append(Cell(task.Title))
                .Append(" | ")
                .Append(covers.Count > 0 ? string.Join(", ", covers) : "-")
                .Append(" | ")
                .Append(StatusText(task.Status))
                .Append(" | ")
                .Append(owner)
                .Append(" | ")
                .Append(task.EstimateHours is { } h ? $"{h}h" : "-")
                .Append(" | ")
                .Append(task.PullRequest is { } pr ? Cell(pr) : "-")
                .Append(" |\n");
        }
        return Trimmed(text);
    }

    private static StringBuilder FrontMatter(Spec spec, string spaceKey, string part, DateTimeOffset at) =>
        new StringBuilder()
            .Append("---\n")
            .Append("title: \"")
            .Append(spec.Key)
            .Append(' ')
            .Append(Quoted(spec.Title))
            .Append(": ")
            .Append(part)
            .Append("\"\n")
            .Append("key: ")
            .Append(spec.Key)
            .Append('\n')
            .Append("space: ")
            .Append(spaceKey.ToUpperInvariant())
            .Append('\n')
            .Append("phase: ")
            .Append(spec.Phase)
            .Append('\n')
            .Append("version: ")
            .Append(spec.Version.ToString(CultureInfo.InvariantCulture))
            .Append('\n')
            .Append("exported_at: ")
            .Append(at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
            .Append('\n')
            .Append("---\n\n");

    private static string StatusText(SpecTaskStatus status) =>
        status switch
        {
            SpecTaskStatus.InProgress => "In progress",
            _ => status.ToString(),
        };

    private static string OneLine(string text) => text.ReplaceLineEndings(" ").Trim();

    private static string Cell(string text) => OneLine(text).Replace("|", "\\|", StringComparison.Ordinal);

    private static string Quoted(string text) => OneLine(text).Replace("\"", "\\\"", StringComparison.Ordinal);

    private static string Trimmed(StringBuilder text) => text.ToString().TrimEnd() + "\n";
}
