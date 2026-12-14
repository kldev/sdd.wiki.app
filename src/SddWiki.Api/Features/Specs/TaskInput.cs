using SddWiki.Domain;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>A task as the screen sends it; Covers are requirement codes (R1, R3), the assignee someone who sees the space.</summary>
public sealed record TaskInput(
    int Revision,
    string Title,
    string? Notes,
    SpecTaskStatus? Status,
    Guid? AssigneeId,
    int? EstimateHours,
    string? PullRequest,
    IReadOnlyList<string>? Covers
)
{
    internal TaskFields Fields => new(Title, Notes, Status ?? SpecTaskStatus.Todo, AssigneeId, EstimateHours, PullRequest, Covers ?? []);
}

internal static class TaskAssignee
{
    /// <summary>No assignee, or an active person who can see the space.</summary>
    public static async Task<Failure?> CheckAsync(WikiDbContext db, SpecAccess access, Guid? assigneeId, CancellationToken ct)
    {
        if (assigneeId is not { } id)
            return null;
        var person = await db.PersonInSpaceAsync(access.Space, id, SpaceRole.Reader, "/assigneeId", ct);
        return person.TryGet(out _, out var failure) ? null : (Failure?)failure;
    }
}
