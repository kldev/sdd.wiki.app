using SddWiki.Domain.Content;

namespace SddWiki.Domain.Tests.Content;

public sealed class PageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Dan = Guid.CreateVersion7();
    private static readonly Guid Priya = Guid.CreateVersion7();
    private static readonly Guid Ord = Guid.CreateVersion7();

    private const string Design = """
        ---
        title: SPEC-07 Design
        tags: [spec, courier]
        ---
        # Courier route

        Probes as in [the handbook](/hb/kubernetes/probes.md), offline queue in [ADR 0003](../../decisions/0003-offline-queue.md).
        See [requirements](requirements.md#r3), [the web](https://example.com/a.md) and [a picture](map.png).
        """;

    private static (Page Page, PageVersion Version) NewPage(string content = Design) =>
        Page.Create(Ord, "ORD", "specs/SPEC-07-courier-route/design.md", new PageEdit(content, "First draft", Dan, Now)).Ok();

    [Fact]
    public void A_new_page_reads_its_title_tags_and_links_from_the_content()
    {
        var (page, version) = NewPage();

        Assert.Equal(("SPEC-07 Design", 1, 1, Design), (page.Title, page.CurrentVersion, version.Number, page.Content));
        Assert.Equal(["spec", "courier"], page.Tags);
        Assert.Equal(
            [
                ("HB", "kubernetes/probes.md"),
                ("ORD", "decisions/0003-offline-queue.md"),
                ("ORD", "specs/SPEC-07-courier-route/requirements.md"),
            ],
            page.Links.Select(l => (l.TargetSpaceKey, l.TargetPath))
        );
    }

    [Theory]
    [InlineData("# Courier route\n\ntext", "Courier route")]
    [InlineData("---\ntitle: \"Quoted\"\n---\n# Heading", "Quoted")]
    [InlineData("no heading at all", "design")]
    public void The_title_comes_from_front_matter_then_the_heading_then_the_file_name(string content, string title) =>
        Assert.Equal(title, NewPage(content).Page.Title);

    [Fact]
    public void Tags_can_be_a_yaml_list()
    {
        var front = FrontMatter.Read("---\ntags:\n  - Spec\n  - api\nsummary: Short\n---\nbody", "a.md");

        Assert.Equal(["spec", "api"], front.Tags);
        Assert.Equal("Short", front.Summary);
    }

    [Fact]
    public void Saving_on_an_old_version_is_a_conflict_and_the_same_text_makes_no_version()
    {
        var (page, first) = NewPage();

        var saved = page.Save(1, first.Content, "ORD", new PageEdit(Design + "\nMore.", "Added a line", Priya, Now.AddHours(1))).Ok();
        var stale = page.Save(1, saved.NewVersion!.Content, "ORD", new PageEdit(Design + "\nOther.", "Mine", Dan, Now.AddHours(2)));
        var same = page.Save(
            2,
            saved.NewVersion.Content,
            "ORD",
            new PageEdit((Design + "\nMore.").Replace("\n", "\r\n"), "Nothing", Dan, Now)
        );

        Assert.Equal((2, Priya), (page.CurrentVersion, page.UpdatedById));
        Assert.Equal("page.version_conflict", stale.Failure().Is<Conflict>().Problems[0].Code);
        Assert.Null(same.Ok().NewVersion);
        Assert.Equal(2, page.CurrentVersion);
    }

    [Fact]
    public void A_note_is_required_and_pages_stay_under_two_megabytes()
    {
        var problems = Page.Create(Ord, "ORD", "notes/a.md", new PageEdit(new string('x', Page.MaxContentBytes + 1), " ", Dan, Now))
            .Failure()
            .Is<InvalidData>()
            .Problems.Select(p => p.Code);

        Assert.Equal(["page.too_large", "page.note_required"], problems);
    }

    [Fact]
    public void Restoring_makes_a_new_version_that_says_where_it_came_from()
    {
        var (page, first) = NewPage();
        var second = page.Save(1, first.Content, "ORD", new PageEdit("# Rewritten", "Rewrite", Priya, Now)).Ok().NewVersion!;

        var restored = page.Restore(first, "ORD", Dan, Now.AddDays(1)).Ok();

        Assert.Equal(
            (3, VersionOrigin.Restore, 1, "Restored version 1"),
            (restored.Number, restored.Origin, restored.RestoredFrom, restored.Note)
        );
        Assert.Equal("SPEC-07 Design", page.Title);
        page.Restore(restored, "ORD", Dan, Now).Failure().Is<Conflict>();
        Assert.Equal(2, second.Number);
    }

    [Fact]
    public void Moving_keeps_the_id_and_deleting_hides_the_page()
    {
        var (page, _) = NewPage();
        var id = page.Id;

        page.Move("specs/SPEC-07-courier-route/DESIGN-v2.md").Ok();
        page.Move("specs/SPEC-07-courier-route/DESIGN-v2.md").Failure().Is<Conflict>();
        page.Delete(Now).Ok();

        Assert.Equal((id, "specs/spec-07-courier-route/design-v2.md"), (page.Id, page.PathKey));
        Assert.Empty(page.Links);
        page.Save(1, "", "ORD", new PageEdit("x", "y", Dan, Now)).Failure().Is<NotFound>();
    }

    [Theory]
    [InlineData("notes/a.txt")]
    [InlineData("../a.md")]
    [InlineData("notes//a.md")]
    [InlineData("notes/.md")]
    [InlineData("notes/a b.md")]
    public void Paths_are_checked(string path) =>
        Assert.StartsWith("page.path", ContentPath.Page(path).Failure().Problems[0].Code, StringComparison.Ordinal);

    [Fact]
    public void Links_out_of_the_space_root_are_ignored() => Assert.Empty(PageLinks.Find("[up](../../outside.md)", "ORD", "notes/a.md"));

    [Fact]
    public void The_diff_marks_removed_and_added_lines()
    {
        var diff = LineDiff.Compare("a\nb\nc\nd", "a\nc\nx\nd");

        Assert.Equal(
            [(DiffKind.Same, "a"), (DiffKind.Removed, "b"), (DiffKind.Same, "c"), (DiffKind.Added, "x"), (DiffKind.Same, "d")],
            diff.Select(l => (l.Kind, l.Text))
        );
    }
}

public sealed class SearchQueryTests
{
    [Theory]
    [InlineData("cour rout", "cour:* & rout:*")]
    [InlineData("  R3: 'order' & | ! (x)", "r3:* & order:* & x:*")]
    [InlineData("Żółw żółw", "żółw:*")]
    public void Words_become_prefixes_that_must_all_match(string typed, string query) => Assert.Equal(query, SearchQuery.Parse(typed).Ok());

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("&|!")]
    public void Too_little_to_search_is_refused(string typed) => SearchQuery.Parse(typed).Failure().Is<InvalidData>();
}
