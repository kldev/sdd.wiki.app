using SddWiki.Domain.Specs;

namespace SddWiki.Domain.Tests.Specs;

public sealed class SpecMarkdownTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.CreateVersion7();
    private static readonly Guid Tomas = Guid.CreateVersion7();

    private static Spec Courier()
    {
        var spec = Spec.Create(Guid.CreateVersion7(), 7, "Courier \"route\"", "Routes for couriers.", Owner, Now).TryGet(out var s, out _)
            ? s
            : throw new InvalidOperationException();
        SpecEdit Edit() => new(spec.Revision, Owner, Now);
        spec.AddRequirement(
            Edit(),
            new RequirementText("Route of the day", "As a courier, I want my stops.", [new(null, "WHEN signed in, SHALL show stops.")])
        );
        spec.AddRequirement(
            Edit(),
            new RequirementText("Proof", null, [new(null, "SHALL ask for a signature."), new(null, "SHALL keep a | photo.")])
        );
        spec.AddTask(Edit(), new TaskFields("Route API", null, SpecTaskStatus.InProgress, Tomas, 8, "#12", ["R1", "R2"]));
        spec.AddTask(Edit(), new TaskFields("Signature | pad", null, SpecTaskStatus.Todo, null, null, null, []));
        spec.SaveDesign(Edit(), "## Architecture\r\n\r\nOne service.\r\n", null);
        return spec;
    }

    [Fact]
    public void Requirements_are_written_with_codes_and_criteria()
    {
        var export = SpecMarkdown.Export(Courier(), "prj", _ => "tsilva", Now);

        Assert.Equal(
            """
            ---
            title: "SPEC-07 Courier \"route\": requirements"
            key: SPEC-07
            space: PRJ
            phase: Requirements
            version: 1
            exported_at: 2026-12-14T09:00:00Z
            ---

            Routes for couriers.

            ## R1 Route of the day

            As a courier, I want my stops.

            - R1.1 WHEN signed in, SHALL show stops.

            ## R2 Proof

            - R2.1 SHALL ask for a signature.
            - R2.2 SHALL keep a | photo.

            """.ReplaceLineEndings("\n"),
            export.Requirements
        );
    }

    [Fact]
    public void Tasks_are_a_table_with_logins_and_escaped_cells()
    {
        var export = SpecMarkdown.Export(Courier(), "prj", id => id == Tomas ? "tsilva" : null, Now);

        var rows = export.Tasks.Split('\n').Where(l => l.StartsWith("| T", StringComparison.Ordinal)).ToList();
        Assert.Equal(
            ["| T2 | Signature \\| pad | - | Todo | - | - | - |", "| T1 | Route API | R1, R2 | In progress | @tsilva | 8h | #12 |"],
            rows
        );
    }

    [Fact]
    public void The_design_keeps_its_text_with_unix_line_ends()
    {
        var export = SpecMarkdown.Export(Courier(), "prj", _ => null, Now);

        Assert.EndsWith("---\n\n## Architecture\n\nOne service.\n", export.Design, StringComparison.Ordinal);
        Assert.Equal(export.Design, export.File("DESIGN.md"));
        Assert.Null(export.File("notes.md"));
    }
}
