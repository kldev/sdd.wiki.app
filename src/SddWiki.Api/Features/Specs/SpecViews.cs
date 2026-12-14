using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>A pending request to approve: who is asked, by whom, for which phase and version.</summary>
public sealed record PendingApproval(Guid Id, SpecPhase Phase, int SpecVersion, PersonRef Approver, DateTimeOffset RequestedAt);

/// <summary>A spec on the list, with its progress counted from the pages.</summary>
public sealed record SpecItem(
    string Key,
    string SpaceKey,
    string SpaceName,
    string Folder,
    string Title,
    SpecPhase Phase,
    int Version,
    PersonRef Owner,
    int RequirementCount,
    int ApprovedCount,
    int ChangedCount,
    int TaskCount,
    int DoneCount,
    int HoursTotal,
    int HoursDone,
    bool FilesMissing,
    PendingApproval? PendingApproval,
    DateTimeOffset UpdatedAt
);

public sealed record SpecRequirementView(
    string Code,
    string Title,
    string? Story,
    IReadOnlyList<string> Criteria,
    RequirementState State,
    int? ChangedInVersion,
    IReadOnlyList<string> CoveredBy
);

public sealed record SpecTaskView(
    string Code,
    string Title,
    SpecTaskStatus Status,
    string? OwnerLogin,
    PersonRef? Owner,
    int? EstimateHours,
    IReadOnlyList<string> Covers,
    string? PullRequest,
    bool NeedsReview
);

public sealed record SpecApprovalView(
    Guid Id,
    SpecPhase Phase,
    int SpecVersion,
    PersonRef Approver,
    PersonRef RequestedBy,
    DateTimeOffset RequestedAt,
    ApprovalStatus Status,
    DateTimeOffset? DecidedAt,
    string? Comment
);

public sealed record SpecPhaseChangeView(SpecPhase From, SpecPhase To, PersonRef ChangedBy, DateTimeOffset ChangedAt, Guid? ApprovalId);

/// <summary>One of the three pages: its path always, its id when it exists.</summary>
public sealed record SpecFile(string Name, string Path, Guid? PageId);

/// <summary>
/// A spec as its screen shows it. CanManage: may change the phase and ask for approvals (the spec's owner or an Admin
/// of the space, while the space is not archived).
/// </summary>
public sealed record SpecDetail(
    SpecItem Spec,
    IReadOnlyList<SpecFile> Files,
    IReadOnlyList<SpecRequirementView> Requirements,
    IReadOnlyList<SpecTaskView> Tasks,
    IReadOnlyList<SpecApprovalView> Approvals,
    IReadOnlyList<SpecPhaseChangeView> PhaseChanges,
    SpaceRole MyRole,
    bool CanManage
);

/// <summary>The spec with its space and the person's role there.</summary>
internal sealed record SpecAccess(Spec Spec, Space Space, User Me, SpaceRole Role)
{
    /// <summary>The owner of the spec or an Admin of the space; Editor at least, so an archived space stays frozen.</summary>
    public bool CanManage => Role >= SpaceRole.Editor && (Role == SpaceRole.Admin || Spec.OwnerId == Me.Id);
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
            var key = (specKey ?? "").Trim().ToUpperInvariant();
            var spec = await db
                .Specs.Include(s => s.Requirements)
                .Include(s => s.Tasks)
                .Include(s => s.Approvals)
                .Include(s => s.PhaseChanges)
                .AsSplitQuery()
                .SingleOrDefaultAsync(s => s.SpaceId == found.Space.Id && s.Key == key, ct);
            return spec is null ? NotFound(key) : new SpecAccess(spec, found.Space, found.Me, found.Role);
        }

        public async Task<Dictionary<Guid, PersonRef>> PeopleAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var wanted = ids.Distinct().ToList();
            return await db
                .Users.AsNoTracking()
                .Where(u => wanted.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => new PersonRef(u.Id, u.Login, u.FullName), ct);
        }

        public async Task<SpecDetail> SpecDetailAsync(SpecAccess access, CancellationToken ct)
        {
            var spec = access.Spec;
            var people = await db.PeopleAsync(
                [
                    spec.OwnerId,
                    .. spec.Tasks.Select(t => t.AssigneeId).OfType<Guid>(),
                    .. spec.Approvals.SelectMany(a => new[] { a.ApproverId, a.RequestedById }),
                    .. spec.PhaseChanges.Select(c => c.ChangedById),
                ],
                ct
            );
            var paths = SpecFiles.All.Select(f => $"{spec.Folder}/{f}").ToList();
            var keys = paths.Select(ContentPath.Key).ToList();
            var pages = await db
                .Pages.AsNoTracking()
                .Where(p => p.SpaceId == spec.SpaceId && p.DeletedAt == null && keys.Contains(p.PathKey))
                .ToDictionaryAsync(p => p.PathKey, p => p.Id, ct);

            var tasks = spec.Tasks.OrderBy(t => t.Position).ToList();
            return new SpecDetail(
                spec.ToItem(access.Space, people),
                SpecFiles
                    .All.Select((name, i) => new SpecFile(name, paths[i], pages.TryGetValue(keys[i], out var id) ? id : null))
                    .ToList(),
                spec.Requirements.OrderBy(r => r.Position)
                    .Select(r => new SpecRequirementView(
                        r.Code,
                        r.Title,
                        r.Story,
                        r.Criteria,
                        r.State,
                        r.ChangedInVersion,
                        tasks.Where(t => t.Covers.Contains(r.Code)).Select(t => t.Code).ToList()
                    ))
                    .ToList(),
                tasks
                    .Select(t => new SpecTaskView(
                        t.Code,
                        t.Title,
                        t.Status,
                        t.OwnerLogin,
                        t.AssigneeId is { } id ? people.GetValueOrDefault(id) : null,
                        t.EstimateHours,
                        t.Covers,
                        t.PullRequest,
                        spec.NeedsReview(t)
                    ))
                    .ToList(),
                spec.Approvals.OrderByDescending(a => a.RequestedAt)
                    .Select(a => new SpecApprovalView(
                        a.Id,
                        a.Phase,
                        a.SpecVersion,
                        people[a.ApproverId],
                        people[a.RequestedById],
                        a.RequestedAt,
                        a.Status,
                        a.DecidedAt,
                        a.Comment
                    ))
                    .ToList(),
                spec.PhaseChanges.OrderByDescending(c => c.ChangedAt)
                    .Select(c => new SpecPhaseChangeView(c.FromPhase, c.ToPhase, people[c.ChangedById], c.ChangedAt, c.ApprovalId))
                    .ToList(),
                access.Role,
                access.CanManage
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
                spec.Folder,
                spec.Title,
                spec.Phase,
                spec.Version,
                people[spec.OwnerId],
                spec.Requirements.Count,
                spec.Requirements.Count(r => r.State == RequirementState.Approved),
                spec.Requirements.Count(r => r.State == RequirementState.Changed),
                spec.Tasks.Count,
                spec.Tasks.Count(t => t.Status == SpecTaskStatus.Done),
                spec.Tasks.Sum(t => t.EstimateHours ?? 0),
                spec.Tasks.Where(t => t.Status == SpecTaskStatus.Done).Sum(t => t.EstimateHours ?? 0),
                spec.FilesMissing,
                pending is null
                    ? null
                    : new PendingApproval(pending.Id, pending.Phase, pending.SpecVersion, people[pending.ApproverId], pending.RequestedAt),
                spec.UpdatedAt
            );
        }
    }
}
