using SddWiki.Domain.Specs;

namespace SddWiki.Domain.Tests.Specs;

public sealed class SpecTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.CreateVersion7();
    private static readonly Guid Client = Guid.CreateVersion7();
    private static readonly Guid Tomas = Guid.CreateVersion7();

    private static SpecEdit Edit(Spec spec, Guid? actor = null) => new(spec.Revision, actor ?? Owner, Now);

    private static RequirementText Requirement(string title, params string[] criteria) =>
        new(title, $"As a courier, I want {title.ToLowerInvariant()}.", [.. criteria.Select(c => new CriterionText(null, c))]);

    private static TaskFields Task(string title, params string[] covers) => new(title, null, SpecTaskStatus.Todo, Tomas, 8, null, covers);

    private static T Ok<T>(Result<T> result)
        where T : notnull
    {
        if (!result.TryGet(out var value, out var failure))
            Assert.Fail(string.Join("; ", failure.Problems.Select(p => p.Code)));
        return value!;
    }

    private static string CodeOf<T>(Result<T> result)
        where T : notnull
    {
        Assert.False(result.TryGet(out _, out var failure));
        return failure.Problems[0].Code;
    }

    /// <summary>SPEC-07 with R1 and R2 (one criterion each) and T1 covering R1.</summary>
    private static Spec NewSpec()
    {
        var spec = Ok(Spec.Create(Guid.CreateVersion7(), 7, "Courier route", "Routes for couriers.", Owner, Now));
        Ok(spec.AddRequirement(Edit(spec), Requirement("Route of the day", "WHEN signed in, the app SHALL show the stops.")));
        Ok(spec.AddRequirement(Edit(spec), Requirement("Proof of delivery", "WHEN handed over, the app SHALL ask for a signature.")));
        Ok(spec.AddTask(Edit(spec), Task("Route API", "R1")));
        return spec;
    }

    /// <summary>The requirements of version 1 approved by the client.</summary>
    private static Spec Approved()
    {
        var spec = NewSpec();
        var approval = Ok(spec.RequestApproval(Edit(spec), Client));
        Ok(spec.Decide(approval.Id, Client, ApprovalDecision.Approve, null, Now));
        return spec;
    }

    [Fact]
    public void A_new_spec_starts_in_requirements_with_codes_from_counters()
    {
        var spec = NewSpec();

        Assert.Equal(("SPEC-07", SpecPhase.Requirements, 1), (spec.Key, spec.Phase, spec.Version));
        Assert.Equal(["R1", "R2"], spec.Requirements.Select(r => r.Code));
        Assert.Equal(["T1"], spec.Tasks.Select(t => t.Code));
        Assert.Equal([1], spec.Requirements[0].Criteria.Select(c => c.Number));
        Assert.All(spec.Requirements, r => Assert.Equal(RequirementState.Draft, r.State));
        // created + two requirements + one task, each a revision and an entry in the history
        Assert.Equal(4, spec.Revision);
        Assert.Equal(
            [SpecChangeKind.Created, SpecChangeKind.RequirementAdded, SpecChangeKind.RequirementAdded, SpecChangeKind.TaskAdded],
            spec.Changes.Select(c => c.Kind)
        );
    }

    [Theory]
    [InlineData("SPEC-07", 7)]
    [InlineData("spec-7", 7)]
    [InlineData(" SPEC-123 ", 123)]
    [InlineData("SPEC-0", null)]
    [InlineData("SPEC-x", null)]
    [InlineData("R1", null)]
    public void The_key_names_the_number(string key, int? number) => Assert.Equal(number, Spec.NumberOf(key));

    [Fact]
    public void A_change_based_on_an_old_revision_is_refused()
    {
        var spec = NewSpec();
        var old = new SpecEdit(spec.Revision - 1, Owner, Now);

        Assert.Equal("spec.stale", CodeOf(spec.EditHeader(old, "Other title", null)));
        Assert.Equal("Courier route", spec.Title);
    }

    [Fact]
    public void A_removed_requirement_leaves_its_code_unused_and_its_tasks()
    {
        var spec = NewSpec();

        Ok(spec.RemoveRequirement(Edit(spec), "R1"));
        var added = Ok(spec.AddRequirement(Edit(spec), Requirement("Breaks", "WHEN a break starts, the app SHALL pause the route.")));

        Assert.Equal("R3", added.Code);
        Assert.Equal(["R2", "R3"], spec.Requirements.OrderBy(r => r.Position).Select(r => r.Code));
        Assert.Empty(spec.CoversOf(spec.Tasks[0]));
    }

    [Fact]
    public void Criteria_sent_back_with_their_number_keep_their_code()
    {
        var spec = NewSpec();
        Ok(
            spec.EditRequirement(
                Edit(spec),
                "R1",
                new RequirementText(
                    "Route of the day",
                    null,
                    [new(null, "A new first one."), new(1, "WHEN signed in, the app SHALL show the stops.")]
                )
            )
        );

        var criteria = spec.Requirements[0].Criteria.OrderBy(c => c.Position).Select(c => (c.Number, c.Text)).ToList();
        Assert.Equal([(2, "A new first one."), (1, "WHEN signed in, the app SHALL show the stops.")], criteria);
        Assert.Equal(
            "spec.criterion_not_found",
            CodeOf(spec.EditRequirement(Edit(spec), "R1", new RequirementText("Route", null, [new(9, "No such one.")])))
        );
    }

    [Fact]
    public void Approving_the_requirements_approves_their_text()
    {
        var spec = Approved();

        Assert.All(spec.Requirements, r => Assert.Equal(RequirementState.Approved, r.State));
        Assert.Equal(1, spec.ApprovedVersion);
        Ok(spec.ChangePhase(Edit(spec), SpecPhase.Design));
        Assert.Equal(SpecPhase.Design, spec.Phase);
    }

    [Fact]
    public void Changing_an_approved_requirement_opens_a_new_version_once_and_marks_its_tasks()
    {
        var spec = Approved();

        Ok(
            spec.EditRequirement(
                Edit(spec),
                "R1",
                Requirement("Route of the day", "WHEN signed in, the app SHALL show the stops in order.")
            )
        );
        Ok(spec.EditRequirement(Edit(spec), "R2", Requirement("Proof of delivery", "WHEN handed over, the app SHALL ask for a photo.")));

        Assert.Equal(2, spec.Version);
        Assert.Equal([RequirementState.Changed, RequirementState.Changed], spec.Requirements.Select(r => r.State));
        Assert.Equal([2, 2], spec.Requirements.Select(r => r.ChangedInVersion));
        Assert.True(spec.NeedsReview(spec.Tasks[0]));
    }

    [Fact]
    public void Back_to_the_approved_text_the_requirement_is_approved_again()
    {
        var spec = Approved();
        var original = Requirement("Route of the day", "WHEN signed in, the app SHALL show the stops.");

        Ok(spec.EditRequirement(Edit(spec), "R1", Requirement("Route of the day", "Something else.")));
        Ok(spec.EditRequirement(Edit(spec), "R1", original));

        Assert.Equal(RequirementState.Approved, spec.Requirements[0].State);
        Assert.False(spec.NeedsReview(spec.Tasks[0]));
    }

    [Fact]
    public void A_change_of_the_requirements_outdates_a_pending_approval()
    {
        var spec = NewSpec();
        var approval = Ok(spec.RequestApproval(Edit(spec), Client));

        Ok(spec.AddRequirement(Edit(spec), Requirement("Breaks", "WHEN a break starts, the app SHALL pause.")));

        Assert.Equal(ApprovalStatus.Outdated, approval.Status);
        Assert.Equal("spec.approval_closed", CodeOf(spec.Decide(approval.Id, Client, ApprovalDecision.Approve, null, Now)));
    }

    [Fact]
    public void An_approved_requirement_is_removed_only_in_the_requirements_phase()
    {
        var spec = Approved();
        Ok(spec.ChangePhase(Edit(spec), SpecPhase.Design));

        Assert.Equal("spec.requirement_approved", CodeOf(spec.RemoveRequirement(Edit(spec), "R1")));

        Ok(spec.ChangePhase(Edit(spec), SpecPhase.Requirements));
        Ok(spec.RemoveRequirement(Edit(spec), "R1"));
    }

    [Fact]
    public void Design_needs_approved_requirements_with_criteria()
    {
        var spec = Ok(Spec.Create(Guid.CreateVersion7(), 1, "Empty", null, Owner, Now));
        Assert.Equal("spec.no_requirements", CodeOf(spec.ChangePhase(Edit(spec), SpecPhase.Design)));

        Ok(spec.AddRequirement(Edit(spec), new RequirementText("No criteria yet", null, [])));
        Assert.Equal("spec.criteria_missing", CodeOf(spec.ChangePhase(Edit(spec), SpecPhase.Design)));

        var withCriteria = NewSpec();
        Assert.Equal("spec.requirements_not_approved", CodeOf(withCriteria.ChangePhase(Edit(withCriteria), SpecPhase.Design)));
        Assert.Equal("spec.phase_skip", CodeOf(withCriteria.ChangePhase(Edit(withCriteria), SpecPhase.Tasks)));
    }

    [Fact]
    public void A_rejection_needs_a_comment_and_only_the_person_asked_decides()
    {
        var spec = NewSpec();
        var approval = Ok(spec.RequestApproval(Edit(spec), Client));

        Assert.Equal("spec.not_approver", CodeOf(spec.Decide(approval.Id, Owner, ApprovalDecision.Approve, null, Now)));
        Assert.Equal("spec.comment_required", CodeOf(spec.Decide(approval.Id, Client, ApprovalDecision.Reject, " ", Now)));
        Ok(spec.Decide(approval.Id, Client, ApprovalDecision.Reject, "Split R2.", Now));
        Assert.Equal(ApprovalStatus.Rejected, approval.Status);
    }

    [Fact]
    public void The_design_keeps_its_versions_and_an_approval_names_the_one_approved()
    {
        var spec = Approved();
        Ok(spec.ChangePhase(Edit(spec), SpecPhase.Design));
        Assert.Equal("spec.no_design", CodeOf(spec.RequestApproval(Edit(spec), Client)));

        Ok(spec.SaveDesign(Edit(spec), "## Architecture\n\nOne service.", "First draft"));
        var approval = Ok(spec.RequestApproval(Edit(spec), Client));
        Ok(spec.Decide(approval.Id, Client, ApprovalDecision.Approve, null, Now));
        Assert.False(spec.DesignChangedAfterApproval);

        Ok(spec.SaveDesign(Edit(spec), "## Architecture\n\nTwo services.", null));

        Assert.Equal((1, 2), (approval.DesignNumber, spec.DesignNumber));
        Assert.Equal([1, 2], spec.DesignVersions.Select(v => v.Number));
        Assert.True(spec.DesignChangedAfterApproval);
    }

    [Fact]
    public void Moving_a_task_on_the_board_keeps_the_columns_in_order()
    {
        var spec = NewSpec();
        Ok(spec.AddTask(Edit(spec), Task("Map screen", "R1")));
        Ok(spec.AddTask(Edit(spec), Task("Signature pad", "R2")));

        Ok(spec.SetTaskStatus(Edit(spec), "T3", SpecTaskStatus.InProgress, null));
        Ok(spec.SetTaskStatus(Edit(spec), "T1", SpecTaskStatus.InProgress, 0));

        string[] Column(SpecTaskStatus status) =>
            [.. spec.Tasks.Where(t => t.Status == status).OrderBy(t => t.Position).Select(t => t.Code)];
        Assert.Equal(["T1", "T3"], Column(SpecTaskStatus.InProgress));
        Assert.Equal(["T2"], Column(SpecTaskStatus.Todo));
        Assert.Equal([0], spec.Tasks.Where(t => t.Status == SpecTaskStatus.Todo).Select(t => t.Position));
    }

    [Fact]
    public void A_task_covers_only_requirements_of_the_spec()
    {
        var spec = NewSpec();

        Assert.Equal("spec.requirement_not_found", CodeOf(spec.AddTask(Edit(spec), Task("Nowhere", "R9"))));
        Assert.Equal("spec.estimate_invalid", CodeOf(spec.AddTask(Edit(spec), Task("Too long", "R1") with { EstimateHours = 1000 })));
    }

    [Fact]
    public void Done_needs_every_task_done_and_every_requirement_covered()
    {
        var spec = Approved();
        foreach (var phase in new[] { SpecPhase.Design, SpecPhase.Tasks, SpecPhase.Implementation })
            Ok(spec.ChangePhase(Edit(spec), phase));

        Assert.Equal("spec.tasks_open", CodeOf(spec.ChangePhase(Edit(spec), SpecPhase.Done)));
        Ok(spec.SetTaskStatus(Edit(spec), "T1", SpecTaskStatus.Done, null));
        Assert.Equal("spec.requirements_uncovered", CodeOf(spec.ChangePhase(Edit(spec), SpecPhase.Done)));

        Ok(spec.AddTask(Edit(spec), Task("Signature pad", "R2") with { Status = SpecTaskStatus.Done }));
        Ok(spec.ChangePhase(Edit(spec), SpecPhase.Done));
    }

    [Fact]
    public void The_history_says_where_a_change_came_from()
    {
        var spec = NewSpec();
        Ok(spec.EditHeader(new SpecEdit(spec.Revision, Tomas, Now, ChangeSource.Mcp), "Courier routes", null));

        var last = spec.Changes[^1];
        Assert.Equal((SpecChangeKind.HeaderEdited, ChangeSource.Mcp, Tomas), (last.Kind, last.Source, last.ChangedById));
        Assert.Null(spec.Summary);
    }
}
