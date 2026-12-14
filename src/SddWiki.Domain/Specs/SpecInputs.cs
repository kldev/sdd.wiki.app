namespace SddWiki.Domain.Specs;

/// <summary>
/// Who changes a spec, when, from where, and which revision of it they read. Every change checks the revision (a
/// newer one means someone else saved in between) and raises it.
/// </summary>
public sealed record SpecEdit(int Revision, Guid ActorId, DateTimeOffset Now, ChangeSource Source = ChangeSource.Web);

/// <summary>A criterion as sent: its number when it is already there (to keep the code R3.2), null for a new one.</summary>
public sealed record CriterionText(int? Number, string Text);

/// <summary>The text of a requirement as sent: title, user story and the acceptance criteria in their order.</summary>
public sealed record RequirementText(string Title, string? Story, IReadOnlyList<CriterionText> Criteria);

/// <summary>A task as sent; <see cref="Covers"/> are requirement codes (R1, R3).</summary>
public sealed record TaskFields(
    string Title,
    string? Notes,
    SpecTaskStatus Status,
    Guid? AssigneeId,
    int? EstimateHours,
    string? PullRequest,
    IReadOnlyList<string> Covers
);
