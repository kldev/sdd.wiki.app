namespace SddWiki.Domain.Specs;

/// <summary>
/// A spec folder (aggregate root): what the three pages do not hold - phase, version, owner, approvals and the phase
/// history - plus requirements and tasks read from the pages after every change (<see cref="Sync"/>). The text stays in
/// the pages; nothing here is edited by hand except the phase and the approvals.
/// </summary>
public sealed class Spec
{
    public const int TitleMaxLength = 200;
    public const int CommentMaxLength = 1000;
    public const int ItemTitleMaxLength = 500;
    public const int OwnerLoginMaxLength = 32;
    public const int PullRequestMaxLength = 300;

    private readonly List<SpecRequirement> _requirements = [];
    private readonly List<SpecTask> _tasks = [];
    private readonly List<SpecApproval> _approvals = [];
    private readonly List<SpecPhaseChange> _phaseChanges = [];

    private Spec() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpaceId { get; private init; }

    /// <summary>The folder in the space, e.g. specs/SPEC-07-courier-route.</summary>
    public string Folder { get; private set; } = "";

    /// <summary>Lower-case folder: one spec per folder.</summary>
    public string FolderKey { get; private set; } = "";

    /// <summary>SPEC-07, from the folder name; unique in the space.</summary>
    public string Key { get; private init; } = "";

    public string Title { get; private set; } = "";
    public SpecPhase Phase { get; private set; }

    /// <summary>Starts at 1; grows when an approved requirement changes.</summary>
    public int Version { get; private set; }

    public Guid OwnerId { get; private set; }
    public bool HasRequirements { get; private set; }
    public bool HasDesign { get; private set; }
    public bool HasTasks { get; private set; }
    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<SpecRequirement> Requirements => _requirements;
    public IReadOnlyList<SpecTask> Tasks => _tasks;
    public IReadOnlyList<SpecApproval> Approvals => _approvals;
    public IReadOnlyList<SpecPhaseChange> PhaseChanges => _phaseChanges;

    public bool FilesMissing => !HasRequirements || !HasDesign || !HasTasks;

    /// <summary>The first time one of the spec's pages appears; the person who wrote it owns the spec.</summary>
    public static Spec Create(Guid spaceId, string folder, Guid ownerId, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            SpaceId = spaceId,
            Folder = folder,
            FolderKey = folder.ToLowerInvariant(),
            Key = SpecFiles.KeyOf(folder),
            Title = SpecFiles.TitleFromFolder(folder),
            Phase = SpecPhase.Requirements,
            Version = 1,
            OwnerId = ownerId,
            CreatedAt = now,
            UpdatedAt = now,
        };

    /// <summary>
    /// Reads requirements and tasks again from the pages (null = the page is not there). An approved requirement whose
    /// text changed becomes Changed and the spec gets a new version; a pending approval of the requirements becomes
    /// Outdated as soon as their text changes. Task owners are matched to accounts by login.
    /// </summary>
    public void Sync(
        string? requirements,
        string? tasks,
        bool hasDesign,
        IReadOnlyDictionary<string, Guid> accountsByLogin,
        DateTimeOffset now
    )
    {
        HasRequirements = requirements is not null;
        HasDesign = hasDesign;
        HasTasks = tasks is not null;

        var parsed = SpecParser.Requirements(requirements ?? "");
        Title = Cut(parsed.Title ?? SpecFiles.TitleFromFolder(Folder), TitleMaxLength);
        var textChanged = SyncRequirements(parsed.Requirements);
        if (textChanged)
            foreach (var pending in _approvals.Where(a => a is { Phase: SpecPhase.Requirements, Status: ApprovalStatus.Pending }))
                pending.MarkOutdated();

        var parsedTasks = SpecParser.Tasks(tasks ?? "");
        _tasks.RemoveAll(t => parsedTasks.All(p => p.Code != t.Code));
        for (var i = 0; i < parsedTasks.Count; i++)
        {
            var task = parsedTasks[i];
            var assignee = task.OwnerLogin is { } login && accountsByLogin.TryGetValue(login, out var id) ? id : (Guid?)null;
            var existing = _tasks.SingleOrDefault(t => t.Code == task.Code);
            if (existing is null)
                _tasks.Add(SpecTask.Create(Id, task, assignee, i));
            else
                existing.Update(task, assignee, i);
        }
        UpdatedAt = now;
    }

    private bool SyncRequirements(IReadOnlyList<ParsedRequirement> parsed)
    {
        var changed = _requirements.RemoveAll(r => parsed.All(p => p.Code != r.Code)) > 0;
        var newlyChanged = new List<SpecRequirement>();
        for (var i = 0; i < parsed.Count; i++)
        {
            var requirement = parsed[i];
            var existing = _requirements.SingleOrDefault(r => r.Code == requirement.Code);
            if (existing is null)
            {
                _requirements.Add(SpecRequirement.Create(Id, requirement, i));
                changed = true;
                continue;
            }
            changed |= existing.Hash != requirement.Hash;
            if (existing.Update(requirement, i))
                newlyChanged.Add(existing);
        }
        if (newlyChanged.Count > 0)
        {
            Version++;
            foreach (var requirement in newlyChanged)
                requirement.MarkChanged(Version);
        }
        return changed;
    }

    /// <summary>
    /// One step forward, or back to any earlier phase. Into Design: the requirements of this version are approved and
    /// none is a draft or changed. Into Done: every task is done and every requirement that is not a draft has a task.
    /// </summary>
    public Result<SpecPhaseChange> ChangePhase(SpecPhase to, Guid actorId, DateTimeOffset now)
    {
        if (!Enum.IsDefined(to))
            return Fail.Invalid(new Problem("spec.phase_invalid", "/phase", "Phase: Requirements, Design, Tasks, Implementation or Done."));
        if (to == Phase)
            return Fail.Conflict(new Problem("spec.phase_same", "/phase", $"The spec is already in {Phase}."));
        if (to > Phase + 1)
            return Fail.Conflict(
                new Problem("spec.phase_skip", "/phase", $"From {Phase} the next phase is {Phase + 1}; phases are not skipped.")
            );

        SpecApproval? approval = null;
        if (Phase == SpecPhase.Requirements && to == SpecPhase.Design)
        {
            approval = _approvals.LastOrDefault(a =>
                a is { Phase: SpecPhase.Requirements, Status: ApprovalStatus.Approved } && a.SpecVersion == Version
            );
            if (_requirements.Count == 0)
                return Fail.Conflict(new Problem("spec.no_requirements", null, "Write the requirements first: requirements.md has none."));
            if (approval is null || _requirements.Any(r => r.State != RequirementState.Approved))
                return Fail.Conflict(
                    new Problem(
                        "spec.requirements_not_approved",
                        null,
                        $"The requirements of version {Version} are not approved yet: ask for an approval first."
                    )
                );
        }
        if (to == SpecPhase.Done)
        {
            if (_tasks.Count == 0 || _tasks.Any(t => t.Status != SpecTaskStatus.Done))
                return Fail.Conflict(new Problem("spec.tasks_open", null, "Every task in tasks.md must be Done first."));
            var uncovered = _requirements
                .Where(r => r.State != RequirementState.Draft && !_tasks.Any(t => t.Covers.Contains(r.Code)))
                .Select(r => r.Code)
                .ToList();
            if (uncovered.Count > 0)
                return Fail.Conflict(new Problem("spec.requirements_uncovered", null, $"No task covers {string.Join(", ", uncovered)}."));
        }

        var change = SpecPhaseChange.Create(Id, Phase, to, actorId, approval?.Id, now);
        _phaseChanges.Add(change);
        Phase = to;
        UpdatedAt = now;
        return change;
    }

    /// <summary>
    /// Asks a person to approve the current phase (Requirements or Design) in this version. A pending request for the
    /// same phase is replaced: it becomes Outdated.
    /// </summary>
    public Result<SpecApproval> RequestApproval(Guid approverId, Guid requestedById, DateTimeOffset now)
    {
        if (Phase is not (SpecPhase.Requirements or SpecPhase.Design))
            return Fail.Conflict(new Problem("spec.approval_phase", null, "Approvals are for the Requirements and the Design phase."));
        if (Phase == SpecPhase.Requirements && _requirements.Count == 0)
            return Fail.Conflict(new Problem("spec.no_requirements", null, "Write the requirements first: requirements.md has none."));

        foreach (var pending in _approvals.Where(a => a.Phase == Phase && a.Status == ApprovalStatus.Pending))
            pending.MarkOutdated();
        var approval = SpecApproval.Create(Id, Phase, Version, approverId, requestedById, now);
        _approvals.Add(approval);
        UpdatedAt = now;
        return approval;
    }

    /// <summary>Only the person asked decides, once. Approving the requirements approves their current text.</summary>
    public Result<SpecApproval> Decide(Guid approvalId, Guid deciderId, ApprovalDecision decision, string? comment, DateTimeOffset now)
    {
        var approval = _approvals.SingleOrDefault(a => a.Id == approvalId);
        if (approval is null)
            return Fail.NotFound(new Problem("spec.approval_not_found", null, "There is no such approval request."));
        if (approval.ApproverId != deciderId)
            return Fail.Forbidden(new Problem("spec.not_approver", null, "Only the person asked can decide."));
        if (approval.Status != ApprovalStatus.Pending)
            return Fail.Conflict(
                new Problem(
                    "spec.approval_closed",
                    null,
                    approval.Status == ApprovalStatus.Outdated
                        ? "The text changed after the request: ask again."
                        : "The approval is already decided."
                )
            );
        var text = (comment ?? "").Trim();
        if (decision == ApprovalDecision.Reject && text.Length == 0)
            return Fail.Invalid(new Problem("spec.comment_required", "/comment", "Say what to change when rejecting."));
        if (text.Length > CommentMaxLength)
            return Fail.Invalid(new Problem("spec.comment_too_long", "/comment", $"At most {CommentMaxLength} characters."));

        approval.Decide(decision, text.Length == 0 ? null : text, now);
        if (decision == ApprovalDecision.Approve && approval.Phase == SpecPhase.Requirements)
            foreach (var requirement in _requirements)
                requirement.Approve();
        UpdatedAt = now;
        return approval;
    }

    /// <summary>A task covering a requirement that changed after its approval: someone should look at it again.</summary>
    public bool NeedsReview(SpecTask task) => _requirements.Any(r => r.State == RequirementState.Changed && task.Covers.Contains(r.Code));

    internal static string Cut(string text, int max) => text.Length <= max ? text : text[..max];
}

/// <summary>A requirement read from requirements.md (part of <see cref="Spec"/>).</summary>
public sealed class SpecRequirement
{
    private SpecRequirement() { } // EF Core

    public Guid SpecId { get; private init; }
    public string Code { get; private init; } = "";
    public int Position { get; private set; }
    public string Title { get; private set; } = "";
    public string? Story { get; private set; }
    public List<string> Criteria { get; private set; } = [];
    public string Hash { get; private set; } = "";

    /// <summary>The hash of the text that was approved; null until the first approval.</summary>
    public string? ApprovedHash { get; private set; }

    public RequirementState State { get; private set; }

    /// <summary>The spec version in which the approved text changed.</summary>
    public int? ChangedInVersion { get; private set; }

    internal static SpecRequirement Create(Guid specId, ParsedRequirement parsed, int position)
    {
        var requirement = new SpecRequirement
        {
            SpecId = specId,
            Code = parsed.Code,
            State = RequirementState.Draft,
        };
        requirement.Update(parsed, position);
        return requirement;
    }

    /// <summary>New text; true when an approved requirement just changed (the spec then raises its version).</summary>
    internal bool Update(ParsedRequirement parsed, int position)
    {
        Position = position;
        Title = Spec.Cut(parsed.Title, Spec.ItemTitleMaxLength);
        Story = parsed.Story;
        Criteria = [.. parsed.Criteria];
        Hash = parsed.Hash;
        if (ApprovedHash is null)
            return false;
        if (State == RequirementState.Changed && Hash == ApprovedHash)
        {
            // edited back to the approved text
            State = RequirementState.Approved;
            ChangedInVersion = null;
            return false;
        }
        return State == RequirementState.Approved && Hash != ApprovedHash;
    }

    internal void MarkChanged(int version)
    {
        State = RequirementState.Changed;
        ChangedInVersion = version;
    }

    internal void Approve()
    {
        State = RequirementState.Approved;
        ApprovedHash = Hash;
        ChangedInVersion = null;
    }
}

/// <summary>A task read from tasks.md (part of <see cref="Spec"/>).</summary>
public sealed class SpecTask
{
    private SpecTask() { } // EF Core

    public Guid SpecId { get; private init; }
    public string Code { get; private init; } = "";
    public int Position { get; private set; }
    public string Title { get; private set; } = "";
    public SpecTaskStatus Status { get; private set; }

    /// <summary>The login written in the file (without @); kept even when no account has it.</summary>
    public string? OwnerLogin { get; private set; }

    public Guid? AssigneeId { get; private set; }
    public int? EstimateHours { get; private set; }
    public List<string> Covers { get; private set; } = [];
    public string? PullRequest { get; private set; }

    internal static SpecTask Create(Guid specId, ParsedTask parsed, Guid? assigneeId, int position)
    {
        var task = new SpecTask { SpecId = specId, Code = parsed.Code };
        task.Update(parsed, assigneeId, position);
        return task;
    }

    internal void Update(ParsedTask parsed, Guid? assigneeId, int position)
    {
        Position = position;
        Title = Spec.Cut(parsed.Title, Spec.ItemTitleMaxLength);
        Status = parsed.Status;
        // a login longer than any account can have names nobody
        OwnerLogin = parsed.OwnerLogin is { Length: <= Spec.OwnerLoginMaxLength } login ? login : null;
        AssigneeId = assigneeId;
        EstimateHours = parsed.EstimateHours;
        Covers = [.. parsed.Covers];
        PullRequest = parsed.PullRequest is { } pr ? Spec.Cut(pr, Spec.PullRequestMaxLength) : null;
    }
}

/// <summary>A request to approve a phase in one version of the spec, and the answer (part of <see cref="Spec"/>).</summary>
public sealed class SpecApproval
{
    private SpecApproval() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpecId { get; private init; }
    public SpecPhase Phase { get; private init; }
    public int SpecVersion { get; private init; }
    public Guid ApproverId { get; private init; }
    public Guid RequestedById { get; private init; }
    public DateTimeOffset RequestedAt { get; private init; }
    public ApprovalStatus Status { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? Comment { get; private set; }

    internal static SpecApproval Create(
        Guid specId,
        SpecPhase phase,
        int version,
        Guid approverId,
        Guid requestedById,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            SpecId = specId,
            Phase = phase,
            SpecVersion = version,
            ApproverId = approverId,
            RequestedById = requestedById,
            RequestedAt = now,
            Status = ApprovalStatus.Pending,
        };

    internal void MarkOutdated() => Status = ApprovalStatus.Outdated;

    internal void Decide(ApprovalDecision decision, string? comment, DateTimeOffset now)
    {
        Status = decision == ApprovalDecision.Approve ? ApprovalStatus.Approved : ApprovalStatus.Rejected;
        Comment = comment;
        DecidedAt = now;
    }
}

/// <summary>One change of the phase, never edited (part of <see cref="Spec"/>).</summary>
public sealed class SpecPhaseChange
{
    private SpecPhaseChange() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpecId { get; private init; }
    public SpecPhase FromPhase { get; private init; }
    public SpecPhase ToPhase { get; private init; }
    public Guid ChangedById { get; private init; }
    public DateTimeOffset ChangedAt { get; private init; }

    /// <summary>The approval that let the spec leave Requirements.</summary>
    public Guid? ApprovalId { get; private init; }

    internal static SpecPhaseChange Create(
        Guid specId,
        SpecPhase from,
        SpecPhase to,
        Guid changedById,
        Guid? approvalId,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            SpecId = specId,
            FromPhase = from,
            ToPhase = to,
            ChangedById = changedById,
            ChangedAt = now,
            ApprovalId = approvalId,
        };
}
