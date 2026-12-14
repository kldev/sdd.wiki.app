using SddWiki.Domain.Specs;

namespace SddWiki.Domain.Tests.Specs;

public sealed class SpecTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.CreateVersion7();
    private static readonly Guid Client = Guid.CreateVersion7();
    private static readonly Guid Tomas = Guid.CreateVersion7();
    private static readonly Dictionary<string, Guid> Accounts = new() { ["tsilva"] = Tomas };

    private const string TwoRequirements = """
        # Courier route
        ## R1 Route of the day
        - R1.1 WHEN signed in, SHALL show stops.
        ## R2 Proof of delivery
        - R2.1 WHEN handed over, SHALL ask for a signature.
        """;

    private const string Tasks = """
        ## T1 Route API
        Covers: R1
        Status: Done
        Owner: @tsilva
        Estimate: 8h
        ## T2 Signature pad
        Covers: R2
        Status: In progress
        Owner: @nobody
        """;

    private static Spec NewSpec(string requirements = TwoRequirements, string? tasks = Tasks)
    {
        var spec = Spec.Create(Guid.CreateVersion7(), "specs/SPEC-07-courier-route", Owner, Now);
        spec.Sync(requirements, tasks, hasDesign: true, Accounts, Now);
        return spec;
    }

    private static Spec Approved()
    {
        var spec = NewSpec();
        var approval = spec.RequestApproval(Client, Owner, Now).Ok();
        spec.Decide(approval.Id, Client, ApprovalDecision.Approve, null, Now).Ok();
        return spec;
    }

    [Fact]
    public void Sync_reads_title_requirements_and_tasks_and_matches_owners_to_accounts()
    {
        var spec = NewSpec();

        Assert.Equal(("SPEC-07", "Courier route", SpecPhase.Requirements, 1), (spec.Key, spec.Title, spec.Phase, spec.Version));
        Assert.All(spec.Requirements, r => Assert.Equal(RequirementState.Draft, r.State));
        Assert.Equal([Tomas, null], spec.Tasks.Select(t => t.AssigneeId));
        Assert.Equal("nobody", spec.Tasks[1].OwnerLogin);
        Assert.False(spec.FilesMissing);
    }

    [Fact]
    public void Leaving_requirements_needs_an_approval_of_this_version()
    {
        var spec = NewSpec();
        spec.ChangePhase(SpecPhase.Design, Owner, Now).Failure().Is<Conflict>();

        var approval = spec.RequestApproval(Client, Owner, Now).Ok();
        spec.ChangePhase(SpecPhase.Design, Owner, Now).Failure().Is<Conflict>();
        spec.Decide(approval.Id, Client, ApprovalDecision.Approve, null, Now).Ok();

        var change = spec.ChangePhase(SpecPhase.Design, Owner, Now).Ok();
        Assert.Equal((SpecPhase.Requirements, SpecPhase.Design, approval.Id), (change.FromPhase, change.ToPhase, change.ApprovalId));
        Assert.All(spec.Requirements, r => Assert.Equal(RequirementState.Approved, r.State));
    }

    [Fact]
    public void Only_the_person_asked_decides_and_a_rejection_needs_a_comment()
    {
        var spec = NewSpec();
        var approval = spec.RequestApproval(Client, Owner, Now).Ok();

        spec.Decide(approval.Id, Owner, ApprovalDecision.Approve, null, Now).Failure().Is<Forbidden>();
        spec.Decide(approval.Id, Client, ApprovalDecision.Reject, " ", Now).Failure().Is<InvalidData>();
        var rejected = spec.Decide(approval.Id, Client, ApprovalDecision.Reject, "R2 needs a photo too", Now).Ok();

        Assert.Equal((ApprovalStatus.Rejected, "R2 needs a photo too"), (rejected.Status, rejected.Comment));
        spec.Decide(approval.Id, Client, ApprovalDecision.Approve, null, Now).Failure().Is<Conflict>();
    }

    [Fact]
    public void Changing_an_approved_requirement_raises_the_version_and_flags_the_tasks_covering_it()
    {
        var spec = Approved();

        spec.Sync(
            TwoRequirements.Replace("ask for a signature", "ask for a signature or a photo", StringComparison.Ordinal),
            Tasks,
            true,
            Accounts,
            Now
        );

        Assert.Equal(2, spec.Version);
        Assert.Equal([RequirementState.Approved, RequirementState.Changed], spec.Requirements.Select(r => r.State));
        Assert.Equal(2, spec.Requirements[1].ChangedInVersion);
        Assert.Equal([false, true], spec.Tasks.Select(spec.NeedsReview));
    }

    [Fact]
    public void Formatting_changes_and_edits_back_to_the_approved_text_keep_the_version()
    {
        var spec = Approved();
        var changed = TwoRequirements.Replace("SHALL show stops", "SHALL show the stops", StringComparison.Ordinal);

        spec.Sync(TwoRequirements.Replace("## R1 Route", "##   R1   **Route**", StringComparison.Ordinal), Tasks, true, Accounts, Now);
        Assert.Equal(1, spec.Version);

        spec.Sync(changed, Tasks, true, Accounts, Now);
        spec.Sync(TwoRequirements, Tasks, true, Accounts, Now);
        Assert.Equal(2, spec.Version); // the version that once existed stays
        Assert.All(spec.Requirements, r => Assert.Equal(RequirementState.Approved, r.State));
    }

    [Fact]
    public void A_pending_approval_is_outdated_when_the_requirements_change()
    {
        var spec = NewSpec();
        var approval = spec.RequestApproval(Client, Owner, Now).Ok();

        spec.Sync(TwoRequirements + "\n## R3 Work offline\n", Tasks, true, Accounts, Now);

        Assert.Equal(ApprovalStatus.Outdated, approval.Status);
        spec.Decide(approval.Id, Client, ApprovalDecision.Approve, null, Now).Failure().Is<Conflict>();
    }

    [Fact]
    public void Phases_move_one_step_forward_or_back_to_any_earlier_one()
    {
        var spec = Approved();
        spec.ChangePhase(SpecPhase.Tasks, Owner, Now).Failure().Is<Conflict>();
        spec.ChangePhase(SpecPhase.Design, Owner, Now).Ok();
        spec.ChangePhase(SpecPhase.Tasks, Owner, Now).Ok();
        spec.ChangePhase(SpecPhase.Requirements, Owner, Now).Ok();

        Assert.Equal(SpecPhase.Requirements, spec.Phase);
        Assert.Equal(3, spec.PhaseChanges.Count);
    }

    [Fact]
    public void Done_needs_every_task_done_and_every_requirement_covered()
    {
        var spec = Approved();
        foreach (var phase in new[] { SpecPhase.Design, SpecPhase.Tasks, SpecPhase.Implementation })
            spec.ChangePhase(phase, Owner, Now).Ok();

        spec.ChangePhase(SpecPhase.Done, Owner, Now).Failure().Is<Conflict>();

        spec.Sync(
            TwoRequirements,
            Tasks.Replace("In progress", "Done", StringComparison.Ordinal).Replace("Covers: R2", "Covers: R1", StringComparison.Ordinal),
            true,
            Accounts,
            Now
        );
        Assert.Equal("spec.requirements_uncovered", spec.ChangePhase(SpecPhase.Done, Owner, Now).Failure().Problems[0].Code);

        spec.Sync(TwoRequirements, Tasks.Replace("In progress", "Done", StringComparison.Ordinal), true, Accounts, Now);
        spec.ChangePhase(SpecPhase.Done, Owner, Now).Ok();
    }

    [Fact]
    public void Approvals_are_for_requirements_and_design_only()
    {
        var spec = Approved();
        foreach (var phase in new[] { SpecPhase.Design, SpecPhase.Tasks })
            spec.ChangePhase(phase, Owner, Now).Ok();

        spec.RequestApproval(Client, Owner, Now).Failure().Is<Conflict>();
    }

    [Fact]
    public void A_new_request_outdates_the_pending_one()
    {
        var spec = NewSpec();
        var first = spec.RequestApproval(Client, Owner, Now).Ok();
        var second = spec.RequestApproval(Owner, Owner, Now).Ok();

        Assert.Equal((ApprovalStatus.Outdated, ApprovalStatus.Pending), (first.Status, second.Status));
    }

    [Fact]
    public void Missing_pages_are_flagged()
    {
        var spec = NewSpec(tasks: null);
        Assert.True(spec.FilesMissing);
        Assert.Empty(spec.Tasks);
    }
}
