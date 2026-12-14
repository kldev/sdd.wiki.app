namespace SddWiki.Domain.Specs;

/// <summary>
/// A spec (aggregate root): requirements with acceptance criteria, the design, the tasks, the phase, approvals and the
/// history of all of it. It belongs to a space but is not a page: nothing here is read from files. Every change goes
/// through a method that checks the revision the caller read (<see cref="SpecEdit"/>), raises it and records a
/// <see cref="SpecChange"/>.
/// </summary>
public sealed class Spec
{
    public const int TitleMaxLength = 200;
    public const int SummaryMaxLength = 1000;
    public const int CommentMaxLength = 1000;
    public const int StoryMaxLength = 2000;
    public const int CriterionMaxLength = 1000;
    public const int NotesMaxLength = 4000;
    public const int PullRequestMaxLength = 300;
    public const int NoteMaxLength = 300;
    public const int DesignMaxLength = 1024 * 1024;
    public const int MaxEstimateHours = 999;

    private readonly List<SpecRequirement> _requirements = [];
    private readonly List<SpecTask> _tasks = [];
    private readonly List<SpecApproval> _approvals = [];
    private readonly List<SpecPhaseChange> _phaseChanges = [];
    private readonly List<SpecDesignVersion> _designVersions = [];
    private readonly List<SpecChange> _changes = [];

    private Spec() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpaceId { get; private init; }

    /// <summary>07 in SPEC-07; given by the server from the space's counter, never used twice.</summary>
    public int Number { get; private init; }

    public string Key => KeyOf(Number);
    public string Title { get; private set; } = "";
    public string? Summary { get; private set; }
    public SpecPhase Phase { get; private set; }

    /// <summary>Starts at 1; grows when an approved requirement changes (once per round of changes).</summary>
    public int Version { get; private set; }

    /// <summary>The version whose requirements were approved last; 0 before the first approval.</summary>
    public int ApprovedVersion { get; private set; }

    /// <summary>Grows with every change; the caller sends the one it read.</summary>
    public int Revision { get; private set; }

    public Guid OwnerId { get; private set; }
    public int NextRequirementNumber { get; private set; }
    public int NextTaskNumber { get; private set; }

    /// <summary>The design (Markdown); null until someone writes it.</summary>
    public string? DesignBody { get; private set; }

    /// <summary>The number of the current design version; 0 without a design.</summary>
    public int DesignNumber { get; private set; }

    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The requirements with their stories and criteria as plain text, for search; kept by every change.</summary>
    public string SearchRequirements { get; private set; } = "";

    /// <summary>The tasks and the design as plain text, for search; kept by every change.</summary>
    public string SearchDetails { get; private set; } = "";

    public IReadOnlyList<SpecRequirement> Requirements => _requirements;
    public IReadOnlyList<SpecTask> Tasks => _tasks;
    public IReadOnlyList<SpecApproval> Approvals => _approvals;
    public IReadOnlyList<SpecPhaseChange> PhaseChanges => _phaseChanges;
    public IReadOnlyList<SpecDesignVersion> DesignVersions => _designVersions;
    public IReadOnlyList<SpecChange> Changes => _changes;

    public static string KeyOf(int number) => $"SPEC-{number:00}";

    /// <summary>SPEC-07 → 7; null when it is not a spec key.</summary>
    public static int? NumberOf(string? key) =>
        key?.Trim().ToUpperInvariant() is { } k
        && k.StartsWith("SPEC-", StringComparison.Ordinal)
        && int.TryParse(k[5..], out var n)
        && n > 0
            ? n
            : null;

    /// <summary>A new spec in Requirements, version 1; the person who creates it owns it.</summary>
    public static Result<Spec> Create(
        Guid spaceId,
        int number,
        string title,
        string? summary,
        Guid ownerId,
        DateTimeOffset now,
        ChangeSource source = ChangeSource.Web
    )
    {
        var problems = HeaderProblems(title, summary);
        if (problems.Count > 0)
            return Fail.Invalid(problems);
        var spec = new Spec
        {
            Id = Guid.CreateVersion7(now),
            SpaceId = spaceId,
            Number = number,
            Title = title.Trim(),
            Summary = Optional(summary),
            Phase = SpecPhase.Requirements,
            Version = 1,
            Revision = 1,
            OwnerId = ownerId,
            NextRequirementNumber = 1,
            NextTaskNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        spec._changes.Add(SpecChange.Create(spec.Id, SpecChangeKind.Created, null, $"{spec.Key} created", source, ownerId, now));
        return spec;
    }

    // ---- header ----

    public Result<Done> EditHeader(SpecEdit edit, string title, string? summary)
    {
        if (Stale(edit) is { } stale)
            return stale;
        var problems = HeaderProblems(title, summary);
        if (problems.Count > 0)
            return Fail.Invalid(problems);
        Title = title.Trim();
        Summary = Optional(summary);
        Record(edit, SpecChangeKind.HeaderEdited, null, "Title and summary edited");
        return Done.Value;
    }

    /// <summary>The caller checks that the new owner may edit the space.</summary>
    public Result<Done> ChangeOwner(SpecEdit edit, Guid ownerId, string ownerName)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (ownerId == OwnerId)
            return Done.Value;
        OwnerId = ownerId;
        Record(edit, SpecChangeKind.OwnerChanged, null, $"Owner: {ownerName}");
        return Done.Value;
    }

    // ---- requirements ----

    public Result<SpecRequirement> AddRequirement(SpecEdit edit, RequirementText text)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (RequirementProblems(text, null) is { Count: > 0 } problems)
            return Fail.Invalid(problems);
        var requirement = SpecRequirement.Create(Id, NextRequirementNumber++, _requirements.Count, text, edit.Now);
        _requirements.Add(requirement);
        OutdatePending(SpecPhase.Requirements);
        Record(edit, SpecChangeKind.RequirementAdded, requirement.Code, $"{requirement.Code} added: {requirement.Title}");
        return requirement;
    }

    /// <summary>
    /// New text for a requirement and its criteria at once. An approved requirement whose text now differs from the
    /// approved one becomes Changed; the first such change after an approval raises the version. Back to the approved
    /// text, it is Approved again.
    /// </summary>
    public Result<SpecRequirement> EditRequirement(SpecEdit edit, string code, RequirementText text)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (FindRequirement(code) is not { } requirement)
            return RequirementNotFound(code);
        if (RequirementProblems(text, requirement) is { Count: > 0 } problems)
            return Fail.Invalid(problems);

        var before = requirement.Hash;
        requirement.Update(text, edit.Now);
        if (requirement.Hash == before)
            return requirement;

        if (requirement.ApprovedHash is { } approved)
        {
            if (requirement.Hash == approved)
                requirement.BackToApproved();
            else if (requirement.State == RequirementState.Approved)
            {
                // the first change since the last approval opens a new version
                if (Version == ApprovedVersion)
                    Version++;
                requirement.MarkChanged(Version);
            }
        }
        OutdatePending(SpecPhase.Requirements);
        Record(edit, SpecChangeKind.RequirementEdited, requirement.Code, $"{requirement.Code} edited");
        return requirement;
    }

    /// <summary>A draft goes any time; an approved or changed requirement only while the spec is in Requirements.</summary>
    public Result<Done> RemoveRequirement(SpecEdit edit, string code)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (FindRequirement(code) is not { } requirement)
            return RequirementNotFound(code);
        if (requirement.State != RequirementState.Draft && Phase != SpecPhase.Requirements)
            return Fail.Conflict(
                new Problem(
                    "spec.requirement_approved",
                    null,
                    $"{requirement.Code} was approved: move the spec back to Requirements before removing it."
                )
            );
        _requirements.Remove(requirement);
        foreach (var task in _tasks)
            task.Uncover(requirement.Id);
        Renumber(_requirements);
        OutdatePending(SpecPhase.Requirements);
        Record(edit, SpecChangeKind.RequirementRemoved, requirement.Code, $"{requirement.Code} removed: {requirement.Title}");
        return Done.Value;
    }

    /// <summary>The order of the requirements; every code exactly once.</summary>
    public Result<Done> ReorderRequirements(SpecEdit edit, IReadOnlyList<string> codes)
    {
        if (Stale(edit) is { } stale)
            return stale;
        var ordered = (codes ?? []).Select(FindRequirement).ToList();
        if (ordered.Count != _requirements.Count || ordered.Any(r => r is null) || ordered.Distinct().Count() != ordered.Count)
            return Fail.Invalid(new Problem("spec.order_invalid", "/codes", "Send every requirement code exactly once."));
        for (var i = 0; i < ordered.Count; i++)
            ordered[i]!.MoveTo(i);
        Record(edit, SpecChangeKind.RequirementsReordered, null, "Requirements reordered");
        return Done.Value;
    }

    // ---- tasks ----

    /// <summary>The caller checks that the assignee can see the space.</summary>
    public Result<SpecTask> AddTask(SpecEdit edit, TaskFields fields)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (TaskProblems(fields, out var covers) is { Count: > 0 } problems)
            return Fail.Invalid(problems);
        var position = _tasks.Count(t => t.Status == fields.Status);
        var task = SpecTask.Create(Id, NextTaskNumber++, position, fields, covers);
        _tasks.Add(task);
        Record(edit, SpecChangeKind.TaskAdded, task.Code, $"{task.Code} added: {task.Title}");
        return task;
    }

    public Result<SpecTask> EditTask(SpecEdit edit, string code, TaskFields fields)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (FindTask(code) is not { } task)
            return TaskNotFound(code);
        if (TaskProblems(fields, out var covers) is { Count: > 0 } problems)
            return Fail.Invalid(problems);
        var from = task.Status;
        if (from != fields.Status)
        {
            task.MoveTo(fields.Status, _tasks.Count(t => t.Status == fields.Status));
            Renumber(_tasks.Where(t => t.Status == from).OrderBy(t => t.Position).ToList());
        }
        task.Update(fields, covers);
        Record(edit, SpecChangeKind.TaskEdited, task.Code, $"{task.Code} edited");
        return task;
    }

    /// <summary>A move on the board: new status and, optionally, the place in that column (0 = top).</summary>
    public Result<SpecTask> SetTaskStatus(SpecEdit edit, string code, SpecTaskStatus status, int? position)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (FindTask(code) is not { } task)
            return TaskNotFound(code);
        if (!Enum.IsDefined(status))
            return Fail.Invalid(new Problem("spec.task_status_invalid", "/status", "Status: Todo, InProgress, Review or Done."));

        var from = task.Status;
        var column = _tasks.Where(t => t.Status == status && t != task).OrderBy(t => t.Position).ToList();
        column.Insert(Math.Clamp(position ?? column.Count, 0, column.Count), task);
        task.MoveTo(status, 0);
        Renumber(column);
        if (from != status)
            Renumber(_tasks.Where(t => t.Status == from).OrderBy(t => t.Position).ToList());
        Record(edit, SpecChangeKind.TaskStatus, task.Code, from == status ? $"{task.Code} moved" : $"{task.Code}: {from} → {status}");
        return task;
    }

    public Result<Done> RemoveTask(SpecEdit edit, string code)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (FindTask(code) is not { } task)
            return TaskNotFound(code);
        _tasks.Remove(task);
        Renumber(_tasks.Where(t => t.Status == task.Status).OrderBy(t => t.Position).ToList());
        Record(edit, SpecChangeKind.TaskRemoved, task.Code, $"{task.Code} removed: {task.Title}");
        return Done.Value;
    }

    /// <summary>A task covering a requirement that changed after its approval: someone should look at it again.</summary>
    public bool NeedsReview(SpecTask task) =>
        _requirements.Any(r => r.State == RequirementState.Changed && task.CoveredRequirementIds.Contains(r.Id));

    /// <summary>The codes of the requirements a task covers, in the order of the requirements.</summary>
    public IReadOnlyList<string> CoversOf(SpecTask task) =>
        [.. _requirements.Where(r => task.CoveredRequirementIds.Contains(r.Id)).OrderBy(r => r.Position).Select(r => r.Code)];

    // ---- design ----

    /// <summary>A new version of the design; an empty body is allowed (the design is cleared, history stays).</summary>
    public Result<SpecDesignVersion> SaveDesign(SpecEdit edit, string body, string? note)
    {
        if (Stale(edit) is { } stale)
            return stale;
        var text = (body ?? "").ReplaceLineEndings("\n");
        var problems = new List<Problem>();
        if (text.Length > DesignMaxLength)
            problems.Add(new Problem("spec.design_too_long", "/body", $"At most {DesignMaxLength / 1024} KiB."));
        if (Optional(note) is { Length: > NoteMaxLength })
            problems.Add(new Problem("spec.note_too_long", "/note", $"At most {NoteMaxLength} characters."));
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        DesignNumber++;
        DesignBody = text;
        var version = SpecDesignVersion.Create(Id, DesignNumber, text, Optional(note), edit.ActorId, edit.Now);
        _designVersions.Add(version);
        Record(edit, SpecChangeKind.DesignSaved, $"design v{DesignNumber}", Optional(note) ?? $"Design v{DesignNumber} saved");
        return version;
    }

    /// <summary>The design changed after the last approval of the design.</summary>
    public bool DesignChangedAfterApproval =>
        _approvals.Where(a => a is { Phase: SpecPhase.Design, Status: ApprovalStatus.Approved }).MaxBy(a => a.RequestedAt)
            is { DesignNumber: { } approved }
        && approved != DesignNumber;

    // ---- phase and approvals ----

    /// <summary>
    /// One step forward, or back to any earlier phase. Into Design: at least one requirement, each with a criterion,
    /// and the requirements of this version approved. Into Done: every task is done and every requirement that is not a
    /// draft has a task.
    /// </summary>
    public Result<SpecPhaseChange> ChangePhase(SpecEdit edit, SpecPhase to)
    {
        if (Stale(edit) is { } stale)
            return stale;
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
            if (_requirements.Count == 0)
                return Fail.Conflict(new Problem("spec.no_requirements", null, "Write the requirements first."));
            var bare = _requirements.Where(r => r.Criteria.Count == 0).OrderBy(r => r.Position).Select(r => r.Code).ToList();
            if (bare.Count > 0)
                return Fail.Conflict(
                    new Problem(
                        "spec.criteria_missing",
                        null,
                        $"Every requirement needs an acceptance criterion: {string.Join(", ", bare)}."
                    )
                );
            approval = _approvals.LastOrDefault(a =>
                a is { Phase: SpecPhase.Requirements, Status: ApprovalStatus.Approved } && a.SpecVersion == Version
            );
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
                return Fail.Conflict(new Problem("spec.tasks_open", null, "Every task must be Done first."));
            var uncovered = _requirements
                .Where(r => r.State != RequirementState.Draft && !_tasks.Any(t => t.CoveredRequirementIds.Contains(r.Id)))
                .OrderBy(r => r.Position)
                .Select(r => r.Code)
                .ToList();
            if (uncovered.Count > 0)
                return Fail.Conflict(new Problem("spec.requirements_uncovered", null, $"No task covers {string.Join(", ", uncovered)}."));
        }

        var change = SpecPhaseChange.Create(Id, Phase, to, edit.ActorId, approval?.Id, edit.Now);
        _phaseChanges.Add(change);
        Phase = to;
        Touch(edit.Now);
        return change;
    }

    /// <summary>
    /// Asks a person to approve the current phase (Requirements or Design) in this version. A pending request for the
    /// same phase is replaced: it becomes Outdated. The caller checks that the approver can see the space.
    /// </summary>
    public Result<SpecApproval> RequestApproval(SpecEdit edit, Guid approverId)
    {
        if (Stale(edit) is { } stale)
            return stale;
        if (Phase is not (SpecPhase.Requirements or SpecPhase.Design))
            return Fail.Conflict(new Problem("spec.approval_phase", null, "Approvals are for the Requirements and the Design phase."));
        if (Phase == SpecPhase.Requirements && _requirements.Count == 0)
            return Fail.Conflict(new Problem("spec.no_requirements", null, "Write the requirements first."));
        if (Phase == SpecPhase.Design && DesignBody is not { Length: > 0 })
            return Fail.Conflict(new Problem("spec.no_design", null, "Write the design first."));

        OutdatePending(Phase);
        var approval = SpecApproval.Create(
            Id,
            Phase,
            Version,
            Phase == SpecPhase.Design ? DesignNumber : null,
            approverId,
            edit.ActorId,
            edit.Now
        );
        _approvals.Add(approval);
        Touch(edit.Now);
        return approval;
    }

    /// <summary>
    /// Only the person asked decides, once. No revision: the request names the version it is about, and a change of
    /// the requirements in between makes it Outdated. Approving the requirements approves their current text.
    /// </summary>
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
        if (!Enum.IsDefined(decision))
            return Fail.Invalid(new Problem("spec.decision_invalid", "/decision", "Decision: Approve or Reject."));
        var text = (comment ?? "").Trim();
        if (decision == ApprovalDecision.Reject && text.Length == 0)
            return Fail.Invalid(new Problem("spec.comment_required", "/comment", "Say what to change when rejecting."));
        if (text.Length > CommentMaxLength)
            return Fail.Invalid(new Problem("spec.comment_too_long", "/comment", $"At most {CommentMaxLength} characters."));

        approval.Decide(decision, text.Length == 0 ? null : text, now);
        if (decision == ApprovalDecision.Approve && approval.Phase == SpecPhase.Requirements)
        {
            foreach (var requirement in _requirements)
                requirement.Approve();
            ApprovedVersion = Version;
        }
        Touch(now);
        return approval;
    }

    // ---- helpers ----

    private Failure? Stale(SpecEdit edit) =>
        edit.Revision == Revision
            ? null
            : (Failure?)
                Fail.Conflict(
                    new Problem(
                        "spec.stale",
                        "/revision",
                        $"Someone changed {Key} in the meantime (revision {Revision}, you had {edit.Revision}): load it again."
                    )
                );

    private void Touch(DateTimeOffset now)
    {
        Revision++;
        UpdatedAt = now;
        IndexForSearch();
    }

    /// <summary>The text the database turns into the search vector (the requirements weigh more than tasks and design).</summary>
    private void IndexForSearch()
    {
        SearchRequirements = string.Join(
            '\n',
            _requirements
                .OrderBy(r => r.Position)
                .Select(r =>
                    string.Join(
                        '\n',
                        [
                            $"{r.Code} {r.Title}",
                            r.Story,
                            .. r.Criteria.OrderBy(c => c.Position).Select(c => $"{r.Code}.{c.Number} {c.Text}"),
                        ]
                    )
                )
        );
        SearchDetails = string.Join(
            '\n',
            [.. _tasks.OrderBy(t => t.Number).Select(t => string.Join('\n', $"{t.Code} {t.Title}", t.Notes)), DesignBody]
        );
    }

    private void Record(SpecEdit edit, SpecChangeKind kind, string? target, string summary)
    {
        _changes.Add(SpecChange.Create(Id, kind, target, summary, edit.Source, edit.ActorId, edit.Now));
        Touch(edit.Now);
    }

    private void OutdatePending(SpecPhase phase)
    {
        foreach (var pending in _approvals.Where(a => a.Phase == phase && a.Status == ApprovalStatus.Pending))
            pending.MarkOutdated();
    }

    private SpecRequirement? FindRequirement(string? code) =>
        _requirements.SingleOrDefault(r => string.Equals(r.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    private SpecTask? FindTask(string? code) =>
        _tasks.SingleOrDefault(t => string.Equals(t.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static Failure RequirementNotFound(string code) =>
        Fail.NotFound(new Problem("spec.requirement_not_found", null, $"There is no requirement {code}."));

    private static Failure TaskNotFound(string code) =>
        Fail.NotFound(new Problem("spec.task_not_found", null, $"There is no task {code}."));

    private static void Renumber(List<SpecRequirement> requirements)
    {
        var ordered = requirements.OrderBy(r => r.Position).ToList();
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].MoveTo(i);
    }

    private static void Renumber(List<SpecTask> column)
    {
        for (var i = 0; i < column.Count; i++)
            column[i].MoveTo(column[i].Status, i);
    }

    private static List<Problem> HeaderProblems(string? title, string? summary)
    {
        var problems = new List<Problem>();
        var t = (title ?? "").Trim();
        if (t.Length == 0)
            problems.Add(new Problem("spec.title_required", "/title", "Give the spec a title."));
        else if (t.Length > TitleMaxLength)
            problems.Add(new Problem("spec.title_too_long", "/title", $"At most {TitleMaxLength} characters."));
        if (Optional(summary) is { Length: > SummaryMaxLength })
            problems.Add(new Problem("spec.summary_too_long", "/summary", $"At most {SummaryMaxLength} characters."));
        return problems;
    }

    private static List<Problem> RequirementProblems(RequirementText text, SpecRequirement? existing)
    {
        var problems = new List<Problem>();
        var title = (text.Title ?? "").Trim();
        if (title.Length == 0)
            problems.Add(new Problem("spec.requirement_title_required", "/title", "Give the requirement a title."));
        else if (title.Length > TitleMaxLength)
            problems.Add(new Problem("spec.requirement_title_too_long", "/title", $"At most {TitleMaxLength} characters."));
        if (Optional(text.Story) is { Length: > StoryMaxLength })
            problems.Add(new Problem("spec.story_too_long", "/story", $"At most {StoryMaxLength} characters."));
        var criteria = text.Criteria ?? [];
        for (var i = 0; i < criteria.Count; i++)
        {
            var c = criteria[i];
            var t = (c.Text ?? "").Trim();
            if (t.Length == 0)
                problems.Add(new Problem("spec.criterion_empty", $"/criteria/{i}/text", "A criterion needs text; remove it instead."));
            else if (t.Length > CriterionMaxLength)
                problems.Add(new Problem("spec.criterion_too_long", $"/criteria/{i}/text", $"At most {CriterionMaxLength} characters."));
            if (c.Number is { } n && (existing is null || existing.Criteria.All(x => x.Number != n)))
                problems.Add(
                    new Problem("spec.criterion_not_found", $"/criteria/{i}/number", $"There is no criterion number {n} to keep.")
                );
        }
        if (criteria.Where(c => c.Number is not null).GroupBy(c => c.Number).Any(g => g.Count() > 1))
            problems.Add(new Problem("spec.criterion_twice", "/criteria", "Each criterion number at most once."));
        return problems;
    }

    private List<Problem> TaskProblems(TaskFields fields, out List<Guid> covers)
    {
        var problems = new List<Problem>();
        var title = (fields.Title ?? "").Trim();
        if (title.Length == 0)
            problems.Add(new Problem("spec.task_title_required", "/title", "Give the task a title."));
        else if (title.Length > TitleMaxLength)
            problems.Add(new Problem("spec.task_title_too_long", "/title", $"At most {TitleMaxLength} characters."));
        if (Optional(fields.Notes) is { Length: > NotesMaxLength })
            problems.Add(new Problem("spec.notes_too_long", "/notes", $"At most {NotesMaxLength} characters."));
        if (!Enum.IsDefined(fields.Status))
            problems.Add(new Problem("spec.task_status_invalid", "/status", "Status: Todo, InProgress, Review or Done."));
        if (fields.EstimateHours is { } h && (h < 1 || h > MaxEstimateHours))
            problems.Add(new Problem("spec.estimate_invalid", "/estimateHours", $"Hours from 1 to {MaxEstimateHours}."));
        if (Optional(fields.PullRequest) is { Length: > PullRequestMaxLength })
            problems.Add(new Problem("spec.pull_request_too_long", "/pullRequest", $"At most {PullRequestMaxLength} characters."));
        covers = [];
        foreach (var code in (fields.Covers ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
            if (FindRequirement(code) is { } requirement)
                covers.Add(requirement.Id);
            else
                problems.Add(new Problem("spec.requirement_not_found", "/covers", $"There is no requirement {code}."));
        return problems;
    }

    internal static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
