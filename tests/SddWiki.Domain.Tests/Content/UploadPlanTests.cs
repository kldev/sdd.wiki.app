using SddWiki.Domain.Content;

namespace SddWiki.Domain.Tests.Content;

public sealed class UploadPlanTests
{
    private static readonly ExistingPage Requirements = new(Guid.CreateVersion7(), "specs/SPEC-07/requirements.md", 3);
    private static readonly ExistingPage Design = new(Guid.CreateVersion7(), "specs/SPEC-07/design.md", 2);
    private static readonly ExistingPage DesignTwo = new(Guid.CreateVersion7(), "specs/SPEC-07/design-2.md", 1);

    private static IReadOnlyList<UploadItem> Plan(IReadOnlyDictionary<string, UploadDecision>? choices, params UploadFile[] files) =>
        UploadPlan.Make("specs/SPEC-07", files, [Requirements, Design, DesignTwo], choices).Ok();

    [Fact]
    public void Free_paths_are_new_and_taken_ones_are_replaced_unless_chosen_otherwise()
    {
        var plan = Plan(
            new Dictionary<string, UploadDecision> { ["design.md"] = UploadDecision.KeepBoth, ["tasks.md"] = UploadDecision.Skip },
            new UploadFile("REQUIREMENTS.md", 100),
            new UploadFile("design.md", 100),
            new UploadFile("tasks.md", 100),
            new UploadFile("notes/sync.md", 100)
        );

        Assert.Equal(
            [
                ("specs/SPEC-07/requirements.md", UploadDecision.Replace),
                ("specs/SPEC-07/design-3.md", UploadDecision.KeepBoth),
                ("specs/SPEC-07/tasks.md", UploadDecision.New),
                ("specs/SPEC-07/notes/sync.md", UploadDecision.New),
            ],
            plan.Select(i => (i.TargetPath, i.Decision))
        );
        Assert.Equal((Requirements.Id, 3), (plan[0].ExistingPageId, plan[0].ExistingVersion));
    }

    [Fact]
    public void Files_that_cannot_be_pages_are_rejected_with_a_reason()
    {
        var plan = Plan(
            null,
            new UploadFile("diagram.png", 100),
            new UploadFile("big.md", Page.MaxContentBytes + 1),
            new UploadFile("bad name.md", 10),
            new UploadFile("tasks.md", 10),
            new UploadFile("Tasks.md", 10)
        );

        Assert.Equal(
            [UploadDecision.Rejected, UploadDecision.Rejected, UploadDecision.Rejected, UploadDecision.New, UploadDecision.Rejected],
            plan.Select(i => i.Decision)
        );
        Assert.All(plan.Where(i => i.Decision == UploadDecision.Rejected), i => Assert.False(string.IsNullOrEmpty(i.RejectedBecause)));
    }

    [Fact]
    public void An_empty_upload_or_a_bad_target_folder_is_refused()
    {
        UploadPlan.Make("", [], []).Failure().Is<InvalidData>();
        UploadPlan.Make("bad folder", [new UploadFile("a.md", 1)], []).Failure().Is<InvalidData>();
    }
}
