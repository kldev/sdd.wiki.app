namespace SddWiki.Domain.Specs;

/// <summary>Where a spec is: requirements are written and approved, then the design, then tasks, then the work.</summary>
public enum SpecPhase
{
    Requirements,
    Design,
    Tasks,
    Implementation,
    Done,
}

/// <summary>
/// Draft: not approved yet. Approved: its text is the one that was approved. Changed: edited after the approval -
/// the spec got a new version and the tasks covering it need a look.
/// </summary>
public enum RequirementState
{
    Draft,
    Approved,
    Changed,
}

public enum SpecTaskStatus
{
    Todo,
    InProgress,
    Review,
    Done,
}

/// <summary>Outdated: the requirements changed while the approval was pending - ask again.</summary>
public enum ApprovalStatus
{
    Pending,
    Approved,
    Rejected,
    Outdated,
}

/// <summary>The approver's answer.</summary>
public enum ApprovalDecision
{
    Approve,
    Reject,
}

/// <summary>Where a change came from: the SDD screen, an agent through MCP, or the development seed.</summary>
public enum ChangeSource
{
    Web,
    Mcp,
    Seed,
}

/// <summary>What a <see cref="SpecChange"/> records.</summary>
public enum SpecChangeKind
{
    Created,
    HeaderEdited,
    OwnerChanged,
    RequirementAdded,
    RequirementEdited,
    RequirementRemoved,
    RequirementsReordered,
    TaskAdded,
    TaskEdited,
    TaskStatus,
    TaskRemoved,
    DesignSaved,
}
