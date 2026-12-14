using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>
/// GET /api/specs?space=&amp;phase= - specs in the spaces the person may see, archived ones too, newest change first.
/// </summary>
public static class GetSpecs
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Specs.List, Endpoint).WithName("Get specs").WithSummary("Specs with their progress");

    private static async Task<Ok<List<SpecItem>>> Endpoint(
        [Description("Only this space (its key).")] string? space,
        [Description("Only specs in this phase.")] SpecPhase? phase,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var me = await db.Users.AsNoTracking().SingleAsync(u => u.Id == current.UserId, ct);
        var spaces = (await db.Spaces.AsNoTracking().Include(s => s.Members).ToListAsync(ct))
            .Where(s => SpaceAccess.RoleOf(s, me) is not null)
            .Where(s => space is null || s.Key == Space.NormalizeKey(space))
            .ToDictionary(s => s.Id);
        var ids = spaces.Keys.ToList();

        var query = db.Specs.AsNoTracking().Where(s => ids.Contains(s.SpaceId));
        if (phase is { } wanted)
            query = query.Where(s => s.Phase == wanted);
        var specs = await query
            .Include(s => s.Requirements)
            .Include(s => s.Tasks)
            .Include(s => s.Approvals.Where(a => a.Status == ApprovalStatus.Pending))
            .AsSplitQuery()
            .OrderByDescending(s => s.UpdatedAt)
            .ToListAsync(ct);

        var people = await db.PeopleAsync(
            [.. specs.Select(s => s.OwnerId), .. specs.SelectMany(s => s.Approvals).Select(a => a.ApproverId)],
            ct
        );
        return TypedResults.Ok(specs.Select(s => s.ToItem(spaces[s.SpaceId], people)).ToList());
    }
}

/// <summary>GET /api/spaces/{spaceKey}/specs/{specKey} - one spec with requirements, tasks, approvals and phase history.</summary>
public static class GetSpec
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Specs.ByKey, Endpoint).WithName("Get spec").WithSummary("A spec with requirements, tasks and approvals");

    private static async Task<Results<Ok<SpecDetail>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.SpecForAsync(spaceKey, specKey, current.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);
        return TypedResults.Ok(await db.SpecDetailAsync(access, ct));
    }
}
