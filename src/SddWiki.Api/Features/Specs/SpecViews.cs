using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>A pending request to approve: who is asked, by whom, for which phase and version.</summary>
public sealed record PendingApproval(Guid Id, SpecPhase Phase, int SpecVersion, PersonRef Approver, DateTimeOffset RequestedAt);

/// <summary>A spec on the list, with its progress.</summary>
public sealed record SpecItem(
    string Key,
    string SpaceKey,
    string SpaceName,
    string Title,
    string? Summary,
    SpecPhase Phase,
    int Version,
    int Revision,
    PersonRef Owner,
    int RequirementCount,
    int ApprovedCount,
    int ChangedCount,
    int TaskCount,
    int DoneCount,
    int HoursTotal,
    int HoursDone,
    PendingApproval? PendingApproval,
    DateTimeOffset UpdatedAt
);

/// <summary>An acceptance criterion: its number (sent back to keep it on an edit) and its code R3.2.</summary>
public sealed record SpecCriterionView(int Number, string Code, string Text);

public sealed record SpecRequirementView(
    string Code,
    string Title,
    string? Story,
    IReadOnlyList<SpecCriterionView> Criteria,
    RequirementState State,
    int? ChangedInVersion,
    IReadOnlyList<string> CoveredBy
);

public sealed record SpecTaskView(
    string Code,
    string Title,
    string? Notes,
    SpecTaskStatus Status,
    int Position,
    PersonRef? Assignee,
    int? EstimateHours,
    IReadOnlyList<string> Covers,
    string? PullRequest,
    bool NeedsReview
);

/// <summary>The design as it is now; <see cref="ChangedAfterApproval"/> when a newer version than the approved one exists.</summary>
public sealed record SpecDesignView(string Body, int Number, PersonRef? UpdatedBy, DateTimeOffset? UpdatedAt, bool ChangedAfterApproval);

public sealed record SpecApprovalView(
    Guid Id,
    SpecPhase Phase,
    int SpecVersion,
    int? DesignNumber,
    PersonRef Approver,
    PersonRef RequestedBy,
    DateTimeOffset RequestedAt,
    ApprovalStatus Status,
    DateTimeOffset? DecidedAt,
    string? Comment
);

public sealed record SpecPhaseChangeView(SpecPhase From, SpecPhase To, PersonRef ChangedBy, DateTimeOffset ChangedAt, Guid? ApprovalId);

/// <summary>One entry of the content history; Source says whether it came from the screen, MCP or the seed.</summary>
public sealed record SpecChangeView(
    SpecChangeKind Kind,
    string? Target,
    string Summary,
    ChangeSource Source,
    PersonRef ChangedBy,
    DateTimeOffset ChangedAt
);

/// <summary>
/// A spec as its screen shows it. CanEdit: may change requirements, design and tasks (Editor of a space that is not
/// archived). CanManage: may change the phase, the owner and ask for approvals (the spec's owner or an Admin of the
/// space). CanDelete: an Admin of the space.
/// </summary>
public sealed record SpecDetail(
    SpecItem Spec,
    IReadOnlyList<SpecRequirementView> Requirements,
    IReadOnlyList<SpecTaskView> Tasks,
    SpecDesignView Design,
    IReadOnlyList<SpecApprovalView> Approvals,
    IReadOnlyList<SpecPhaseChangeView> PhaseChanges,
    IReadOnlyList<SpecChangeView> Changes,
    SpaceRole MyRole,
    bool CanEdit,
    bool CanManage,
    bool CanDelete
);

/// <summary>The spec with its space and the person's role there.</summary>
internal sealed record SpecAccess(Spec Spec, Space Space, User Me, SpaceRole Role)
{
    public bool CanEdit => Role >= SpaceRole.Editor;

    /// <summary>The owner of the spec or an Admin of the space; Editor at least, so an archived space stays frozen.</summary>
    public bool CanManage => Role >= SpaceRole.Editor && (Role == SpaceRole.Admin || Spec.OwnerId == Me.Id);

    public bool CanDelete => Role == SpaceRole.Admin;

    public SpecEdit Edit(int revision, DateTimeOffset now) => new(revision, Me.Id, now, ChangeOrigin.Current);
}

internal static class SpecViews
{
    public static Failure NotFound(string key) => Fail.NotFound(new Problem("spec.not_found", null, $"There is no spec {key}."));

    public static Failure NotManager() =>
        Fail.Forbidden(new Problem("spec.manage_denied", null, "Only the owner of the spec or an Admin of the space can do this."));

    extension(WikiDbContext db)
    {
        /// <summary>The spec with everything in it; 404 when the space is hidden from the person, 403 below <paramref name="needed"/>.</summary>
        public async Task<Result<SpecAccess>> SpecForAsync(
            string spaceKey,
            string specKey,
            Guid userId,
            SpaceRole needed,
            CancellationToken ct
        )
        {
            var access = await db.SpaceWithRoleAsync(spaceKey, userId, needed, ct);
            if (!access.TryGet(out var found, out var failure))
                return failure;
            if (Spec.NumberOf(specKey) is not { } number)
                return NotFound((specKey ?? "").Trim().ToUpperInvariant());
            var spec = await db
                .Specs.Include(s => s.Requirements)
                    .ThenInclude(r => r.Criteria)
                .Include(s => s.Tasks)
                .Include(s => s.Approvals)
                .Include(s => s.PhaseChanges)
                .Include(s => s.Changes)
                .AsSplitQuery()
                .SingleOrDefaultAsync(s => s.SpaceId == found.Space.Id && s.Number == number, ct);
            return spec is null ? NotFound(Spec.KeyOf(number)) : new SpecAccess(spec, found.Space, found.Me, found.Role);
        }

        public async Task<Dictionary<Guid, PersonRef>> PeopleAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var wanted = ids.Distinct().ToList();
            return await db
                .Users.AsNoTracking()
                .Where(u => wanted.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => new PersonRef(u.Id, u.Login, u.FullName), ct);
        }

        /// <summary>An active account that can see the space (approver, assignee, owner); 400 on <paramref name="field"/> otherwise.</summary>
        public async Task<Result<User>> PersonInSpaceAsync(Space space, Guid userId, SpaceRole needed, string field, CancellationToken ct)
        {
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct);
            if (user is null || user.Status != UserStatus.Active || SpaceAccess.RoleOf(space, user) is not { } role || role < needed)
                return Fail.Invalid(
                    new Problem(
                        "spec.person_invalid",
                        field,
                        needed == SpaceRole.Reader
                            ? "Pick an active person who can see this space."
                            : $"Pick an active person with the {needed} role in this space."
                    )
                );
            return user;
        }

        public async Task<SpecDetail> SpecDetailAsync(SpecAccess access, CancellationToken ct)
        {
            var spec = access.Spec;
            var designAuthor =
                spec.DesignNumber == 0
                    ? null
                    : await db
                        .Specs.Where(s => s.Id == spec.Id)
                        .SelectMany(s => s.DesignVersions.Where(v => v.Number == s.DesignNumber))
                        .Select(v => new { v.AuthorId, v.CreatedAt })
                        .SingleOrDefaultAsync(ct);
            var people = await db.PeopleAsync(
                [
                    spec.OwnerId,
                    .. spec.Tasks.Select(t => t.AssigneeId).OfType<Guid>(),
                    .. spec.Approvals.SelectMany(a => new[] { a.ApproverId, a.RequestedById }),
                    .. spec.PhaseChanges.Select(c => c.ChangedById),
                    .. spec.Changes.Select(c => c.ChangedById),
                    .. designAuthor is null ? Array.Empty<Guid>() : [designAuthor.AuthorId],
                ],
                ct
            );

            var tasks = spec.Tasks.OrderBy(t => t.Status).ThenBy(t => t.Position).ToList();
            return new SpecDetail(
                spec.ToItem(access.Space, people),
                [
                    .. spec
                        .Requirements.OrderBy(r => r.Position)
                        .Select(r => new SpecRequirementView(
                            r.Code,
                            r.Title,
                            r.Story,
                            [
                                .. r
                                    .Criteria.OrderBy(c => c.Position)
                                    .Select(c => new SpecCriterionView(c.Number, $"{r.Code}.{c.Number}", c.Text)),
                            ],
                            r.State,
                            r.ChangedInVersion,
                            [.. tasks.Where(t => t.CoveredRequirementIds.Contains(r.Id)).Select(t => t.Code)]
                        )),
                ],
                [
                    .. tasks.Select(t => new SpecTaskView(
                        t.Code,
                        t.Title,
                        t.Notes,
                        t.Status,
                        t.Position,
                        t.AssigneeId is { } id ? people.GetValueOrDefault(id) : null,
                        t.EstimateHours,
                        spec.CoversOf(t),
                        t.PullRequest,
                        spec.NeedsReview(t)
                    )),
                ],
                new SpecDesignView(
                    spec.DesignBody ?? "",
                    spec.DesignNumber,
                    designAuthor is null ? null : people.GetValueOrDefault(designAuthor.AuthorId),
                    designAuthor?.CreatedAt,
                    spec.DesignChangedAfterApproval
                ),
                [
                    .. spec
                        .Approvals.OrderByDescending(a => a.RequestedAt)
                        .Select(a => new SpecApprovalView(
                            a.Id,
                            a.Phase,
                            a.SpecVersion,
                            a.DesignNumber,
                            people[a.ApproverId],
                            people[a.RequestedById],
                            a.RequestedAt,
                            a.Status,
                            a.DecidedAt,
                            a.Comment
                        )),
                ],
                [
                    .. spec
                        .PhaseChanges.OrderByDescending(c => c.ChangedAt)
                        .Select(c => new SpecPhaseChangeView(c.FromPhase, c.ToPhase, people[c.ChangedById], c.ChangedAt, c.ApprovalId)),
                ],
                [
                    .. spec
                        .Changes.OrderByDescending(c => c.ChangedAt)
                        .ThenByDescending(c => c.Id)
                        .Select(c => new SpecChangeView(c.Kind, c.Target, c.Summary, c.Source, people[c.ChangedById], c.ChangedAt)),
                ],
                access.Role,
                access.CanEdit,
                access.CanManage,
                access.CanDelete
            );
        }
    }

    extension(Spec spec)
    {
        public SpecItem ToItem(Space space, IReadOnlyDictionary<Guid, PersonRef> people)
        {
            var pending = spec
                .Approvals.Where(a => a.Status == ApprovalStatus.Pending)
                .OrderByDescending(a => a.RequestedAt)
                .FirstOrDefault();
            return new SpecItem(
                spec.Key,
                space.Key.ToLowerInvariant(),
                space.Name,
                spec.Title,
                spec.Summary,
                spec.Phase,
                spec.Version,
                spec.Revision,
                people[spec.OwnerId],
                spec.Requirements.Count,
                spec.Requirements.Count(r => r.State == RequirementState.Approved),
                spec.Requirements.Count(r => r.State == RequirementState.Changed),
                spec.Tasks.Count,
                spec.Tasks.Count(t => t.Status == SpecTaskStatus.Done),
                spec.Tasks.Sum(t => t.EstimateHours ?? 0),
                spec.Tasks.Where(t => t.Status == SpecTaskStatus.Done).Sum(t => t.EstimateHours ?? 0),
                pending is null
                    ? null
                    : new PendingApproval(pending.Id, pending.Phase, pending.SpecVersion, people[pending.ApproverId], pending.RequestedAt),
                spec.UpdatedAt
            );
        }
    }
}
