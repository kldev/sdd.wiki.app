using System.Security.Cryptography;
using System.Text;

namespace SddWiki.Domain.Specs;

/// <summary>A requirement with its acceptance criteria (part of <see cref="Spec"/>).</summary>
public sealed class SpecRequirement
{
    private readonly List<SpecCriterion> _criteria = [];

    private SpecRequirement() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpecId { get; private init; }

    /// <summary>3 in R3; from the spec's counter, never used twice.</summary>
    public int Number { get; private init; }

    public string Code => $"R{Number}";
    public int Position { get; private set; }
    public string Title { get; private set; } = "";
    public string? Story { get; private set; }
    public int NextCriterionNumber { get; private set; }

    /// <summary>Hash of title, story and criteria: tells whether the approved text changed.</summary>
    public string Hash { get; private set; } = "";

    /// <summary>The hash of the text that was approved; null until the first approval.</summary>
    public string? ApprovedHash { get; private set; }

    public RequirementState State { get; private set; }

    /// <summary>The spec version in which the approved text changed.</summary>
    public int? ChangedInVersion { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<SpecCriterion> Criteria => _criteria;

    internal static SpecRequirement Create(Guid specId, int number, int position, RequirementText text, DateTimeOffset now)
    {
        var requirement = new SpecRequirement
        {
            Id = Guid.CreateVersion7(now),
            SpecId = specId,
            Number = number,
            Position = position,
            NextCriterionNumber = 1,
            State = RequirementState.Draft,
        };
        requirement.Update(text, now);
        return requirement;
    }

    /// <summary>Criteria sent with a number keep it (and their code); new ones get the next number; the rest go.</summary>
    internal void Update(RequirementText text, DateTimeOffset now)
    {
        Title = text.Title.Trim();
        Story = Spec.Optional(text.Story);
        var kept = new List<SpecCriterion>();
        var criteria = text.Criteria ?? [];
        for (var i = 0; i < criteria.Count; i++)
        {
            var sent = criteria[i];
            var criterion = sent.Number is { } n
                ? _criteria.Single(c => c.Number == n)
                : SpecCriterion.Create(Id, NextCriterionNumber++, now);
            criterion.Update(sent.Text.Trim(), i);
            kept.Add(criterion);
        }
        _criteria.RemoveAll(c => !kept.Contains(c));
        foreach (var criterion in kept.Where(c => !_criteria.Contains(c)))
            _criteria.Add(criterion);
        Hash = HashOf(Title, Story, [.. kept.Select(c => c.Text)]);
        UpdatedAt = now;
    }

    internal void MoveTo(int position) => Position = position;

    internal void MarkChanged(int version)
    {
        State = RequirementState.Changed;
        ChangedInVersion = version;
    }

    internal void BackToApproved()
    {
        State = RequirementState.Approved;
        ChangedInVersion = null;
    }

    internal void Approve()
    {
        State = RequirementState.Approved;
        ApprovedHash = Hash;
        ChangedInVersion = null;
    }

    private static string HashOf(string title, string? story, IReadOnlyList<string> criteria)
    {
        var text = string.Join('\n', [title, story ?? "", .. criteria]);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];
    }
}

/// <summary>An acceptance criterion, e.g. R3.2 "WHEN offline, the app SHALL queue the confirmation" (part of <see cref="SpecRequirement"/>).</summary>
public sealed class SpecCriterion
{
    private SpecCriterion() { } // EF Core

    public Guid Id { get; private init; }
    public Guid RequirementId { get; private init; }

    /// <summary>2 in R3.2; never used twice within the requirement.</summary>
    public int Number { get; private init; }

    public int Position { get; private set; }
    public string Text { get; private set; } = "";

    internal static SpecCriterion Create(Guid requirementId, int number, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            RequirementId = requirementId,
            Number = number,
        };

    internal void Update(string text, int position)
    {
        Text = text;
        Position = position;
    }
}

/// <summary>A task on the board (part of <see cref="Spec"/>).</summary>
public sealed class SpecTask
{
    private SpecTask() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpecId { get; private init; }

    /// <summary>5 in T5; from the spec's counter, never used twice.</summary>
    public int Number { get; private init; }

    public string Code => $"T{Number}";

    /// <summary>The place in its status column.</summary>
    public int Position { get; private set; }

    public string Title { get; private set; } = "";
    public string? Notes { get; private set; }
    public SpecTaskStatus Status { get; private set; }
    public Guid? AssigneeId { get; private set; }
    public int? EstimateHours { get; private set; }
    public string? PullRequest { get; private set; }
    public List<Guid> CoveredRequirementIds { get; private set; } = [];

    internal static SpecTask Create(Guid specId, int number, int position, TaskFields fields, List<Guid> covers)
    {
        var task = new SpecTask
        {
            Id = Guid.CreateVersion7(),
            SpecId = specId,
            Number = number,
            Position = position,
            Status = fields.Status,
        };
        task.Update(fields, covers);
        return task;
    }

    internal void Update(TaskFields fields, List<Guid> covers)
    {
        Title = fields.Title.Trim();
        Notes = Spec.Optional(fields.Notes);
        AssigneeId = fields.AssigneeId;
        EstimateHours = fields.EstimateHours;
        PullRequest = Spec.Optional(fields.PullRequest);
        CoveredRequirementIds = covers;
    }

    internal void MoveTo(SpecTaskStatus status, int position)
    {
        Status = status;
        Position = position;
    }

    internal void Uncover(Guid requirementId)
    {
        if (CoveredRequirementIds.Contains(requirementId))
            CoveredRequirementIds = [.. CoveredRequirementIds.Where(id => id != requirementId)];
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

    /// <summary>For the Design phase: the design version the request is about.</summary>
    public int? DesignNumber { get; private init; }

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
        int? designNumber,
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
            DesignNumber = designNumber,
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

/// <summary>One saved version of the design, never edited (part of <see cref="Spec"/>).</summary>
public sealed class SpecDesignVersion
{
    private SpecDesignVersion() { } // EF Core

    public Guid SpecId { get; private init; }
    public int Number { get; private init; }
    public string Body { get; private init; } = "";
    public string? Note { get; private init; }
    public Guid AuthorId { get; private init; }
    public DateTimeOffset CreatedAt { get; private init; }

    internal static SpecDesignVersion Create(Guid specId, int number, string body, string? note, Guid authorId, DateTimeOffset now) =>
        new()
        {
            SpecId = specId,
            Number = number,
            Body = body,
            Note = note,
            AuthorId = authorId,
            CreatedAt = now,
        };
}

/// <summary>Who changed what in the spec, and whether on the screen or through MCP; never edited (part of <see cref="Spec"/>).</summary>
public sealed class SpecChange
{
    public const int SummaryMaxLength = 300;

    private SpecChange() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpecId { get; private init; }
    public SpecChangeKind Kind { get; private init; }

    /// <summary>R3, T5, design v4; null for the spec as a whole.</summary>
    public string? Target { get; private init; }

    public string Summary { get; private init; } = "";
    public ChangeSource Source { get; private init; }
    public Guid ChangedById { get; private init; }
    public DateTimeOffset ChangedAt { get; private init; }

    internal static SpecChange Create(
        Guid specId,
        SpecChangeKind kind,
        string? target,
        string summary,
        ChangeSource source,
        Guid changedById,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            SpecId = specId,
            Kind = kind,
            Target = target,
            Summary = summary.Length <= SummaryMaxLength ? summary : summary[..SummaryMaxLength],
            Source = source,
            ChangedById = changedById,
            ChangedAt = now,
        };
}
