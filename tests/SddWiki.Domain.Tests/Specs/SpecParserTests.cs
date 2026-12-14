using SddWiki.Domain.Specs;

namespace SddWiki.Domain.Tests.Specs;

public sealed class SpecParserTests
{
    private const string Requirements = """
        ---
        title: ignored by the parser, the # heading wins
        ---
        # Courier route and proof of delivery

        Intro text that is not a requirement.

        ## R1 Route of the day

        As a courier I want to see today's stops in order,
        so that I do not call the dispatcher.

        - R1.1 WHEN the courier signs in, the app SHALL show the stops in order.
        - **R1.2** WHEN a stop is skipped, the app SHALL move it to the end.

        ## R2. Proof of delivery
        **Story:** As a customer I want a signature.
        1. R2.1 - WHEN the parcel is handed over, the app SHALL ask for a signature.

        ## Notes
        - R9.1 this is under Notes, not a requirement
        """;

    [Fact]
    public void Requirements_come_from_R_headings_with_story_and_criteria()
    {
        var parsed = SpecParser.Requirements(Requirements);

        Assert.Equal("Courier route and proof of delivery", parsed.Title);
        Assert.Equal(["R1", "R2"], parsed.Requirements.Select(r => r.Code));
        var r1 = parsed.Requirements[0];
        Assert.Equal("Route of the day", r1.Title);
        Assert.Equal("As a courier I want to see today's stops in order, so that I do not call the dispatcher.", r1.Story);
        Assert.Equal(
            [
                "WHEN the courier signs in, the app SHALL show the stops in order.",
                "WHEN a stop is skipped, the app SHALL move it to the end.",
            ],
            r1.Criteria
        );
        var r2 = parsed.Requirements[1];
        Assert.Equal(("Proof of delivery", "As a customer I want a signature."), (r2.Title, r2.Story));
        Assert.Single(r2.Criteria);
    }

    [Fact]
    public void The_hash_ignores_formatting_but_not_meaning()
    {
        var first = SpecParser.Requirements("## R1 Route\nAs a courier.\n- R1.1 WHEN x, SHALL y.").Requirements[0];
        var reformatted = SpecParser.Requirements("##  R1   Route\n\nAs a **courier**.\n\n* R1.1  WHEN x, SHALL y.").Requirements[0];
        var changed = SpecParser.Requirements("## R1 Route\nAs a courier.\n- R1.1 WHEN x, SHALL z.").Requirements[0];

        Assert.Equal(first.Hash, reformatted.Hash);
        Assert.NotEqual(first.Hash, changed.Hash);
    }

    [Fact]
    public void Tasks_come_from_headings_with_fields()
    {
        var tasks = SpecParser.Tasks(
            """
            # Tasks

            ## T5 Offline queue in Room
            Covers: R3, R3.2
            **Status:** In progress
            Owner: @TSilva · Estimate: 16h · PR: #141

            ## T6 Idempotency key
            - Covers: R3
            - Status: code review
            - Estimate: 1.5d
            """
        );

        Assert.Equal(2, tasks.Count);
        Assert.Equal(
            new ParsedTask("T5", "Offline queue in Room", SpecTaskStatus.InProgress, "tsilva", 16, ["R3"], "#141"),
            tasks[0],
            new TaskComparer()
        );
        Assert.Equal(
            (SpecTaskStatus.Review, 12, (string?)null, (string?)null),
            (tasks[1].Status, tasks[1].EstimateHours, tasks[1].OwnerLogin, tasks[1].PullRequest)
        );
    }

    [Fact]
    public void Tasks_come_from_a_table_too()
    {
        var tasks = SpecParser.Tasks(
            """
            | ID | Title | Covers | Status | Owner | Estimate | PR |
            |----|-------|--------|--------|-------|----------|----|
            | T1 | Route API | R1 | Done | @tsilva | 8h | #120 |
            | T2 | Map screen | R1, R2 | - | - | - | - |
            | note | not a task | | | | | |
            """
        );

        Assert.Equal(["T1", "T2"], tasks.Select(t => t.Code));
        Assert.Equal(
            (SpecTaskStatus.Done, "tsilva", 8, "#120"),
            (tasks[0].Status, tasks[0].OwnerLogin, tasks[0].EstimateHours, tasks[0].PullRequest)
        );
        Assert.Equal((SpecTaskStatus.Todo, (string?)null, (int?)null), (tasks[1].Status, tasks[1].OwnerLogin, tasks[1].EstimateHours));
        Assert.Equal(["R1", "R2"], tasks[1].Covers);
    }

    [Theory]
    [InlineData("ord/specs/SPEC-07-courier-route/requirements.md", "ord/specs/SPEC-07-courier-route")]
    [InlineData("specs/spec-7/TASKS.md", "specs/spec-7")]
    [InlineData("specs/SPEC-07/notes.md", null)]
    [InlineData("docs/SPEC-07/design.md", null)]
    [InlineData("specs/requirements.md", null)]
    public void Only_the_three_files_in_a_spec_folder_belong_to_a_spec(string path, string? folder) =>
        Assert.Equal(folder, SpecFiles.FolderOf(path));

    [Fact]
    public void The_folder_gives_key_and_a_first_title()
    {
        Assert.Equal("SPEC-07", SpecFiles.KeyOf("specs/spec-7-courier-route"));
        Assert.Equal("Courier route", SpecFiles.TitleFromFolder("specs/SPEC-07-courier-route"));
        Assert.Equal("SPEC-12", SpecFiles.TitleFromFolder("specs/SPEC-12"));
    }

    /// <summary>Records with lists compare the lists by reference; this compares them by items.</summary>
    private sealed class TaskComparer : IEqualityComparer<ParsedTask>
    {
        public bool Equals(ParsedTask? x, ParsedTask? y) =>
            x is not null && y is not null && x with { Covers = [] } == y with { Covers = [] } && x.Covers.SequenceEqual(y.Covers);

        public int GetHashCode(ParsedTask obj) => obj.Code.GetHashCode(StringComparison.Ordinal);
    }
}
