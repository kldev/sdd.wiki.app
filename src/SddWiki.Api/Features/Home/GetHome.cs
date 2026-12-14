using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Security;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Home;

/// <summary>A page that changed lately; SpaceKey is the lower-case key used in paths.</summary>
public sealed record RecentPage(
    Guid PageId,
    string SpaceKey,
    string SpaceName,
    string Path,
    string Title,
    int Version,
    DateTimeOffset UpdatedAt,
    PersonRef UpdatedBy
);

/// <summary>A space on the start page: the person's role, live pages and members.</summary>
public sealed record HomeSpace(
    string Key,
    string Path,
    string Name,
    SpaceVisibility Visibility,
    SpaceRole MyRole,
    int PageCount,
    int MemberCount
);

/// <summary>The start page: what changed lately and the spaces, in what the person may see.</summary>
public sealed record HomeView(IReadOnlyList<RecentPage> RecentPages, IReadOnlyList<HomeSpace> Spaces, int PageCount);

/// <summary>
/// GET /api/home - the start page in one call: the latest changed pages and the spaces (not archived) the person may
/// see, with their page counts. What waits for the person (approvals, locked accounts) comes from their own endpoints.
/// </summary>
public static class GetHome
{
    public const int RecentCount = 8;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Home, Endpoint).WithName("Get home").WithSummary("The start page: recent pages and spaces");

    private static async Task<Ok<HomeView>> Endpoint(CurrentUser current, WikiDbContext db, CancellationToken ct)
    {
        var me = await db.Users.AsNoTracking().SingleAsync(u => u.Id == current.UserId, ct);
        var spaces = (
            await db.Spaces.AsNoTracking().Include(s => s.Members).Where(s => s.ArchivedAt == null).OrderBy(s => s.Name).ToListAsync(ct)
        )
            .Select(s => (Space: s, Role: SpaceAccess.RoleOf(s, me)))
            .Where(s => s.Role is not null)
            .ToList();
        var ids = spaces.Select(s => s.Space.Id).ToList();

        var live = db.Pages.AsNoTracking().Where(p => ids.Contains(p.SpaceId) && p.DeletedAt == null);
        var counts = await live.GroupBy(p => p.SpaceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var recent = await live.OrderByDescending(p => p.UpdatedAt)
            .Take(RecentCount)
            .Select(p => new
            {
                p.Id,
                p.SpaceId,
                p.Path,
                p.Title,
                p.CurrentVersion,
                p.UpdatedAt,
                p.UpdatedById,
            })
            .ToListAsync(ct);
        var authorIds = recent.Select(p => p.UpdatedById).Distinct().ToList();
        var authors = await db
            .Users.AsNoTracking()
            .Where(u => authorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new PersonRef(u.Id, u.Login, u.FullName), ct);
        var byId = spaces.ToDictionary(s => s.Space.Id, s => s.Space);

        return TypedResults.Ok(
            new HomeView(
                recent
                    .Select(p => new RecentPage(
                        p.Id,
                        byId[p.SpaceId].Key.ToLowerInvariant(),
                        byId[p.SpaceId].Name,
                        p.Path,
                        p.Title,
                        p.CurrentVersion,
                        p.UpdatedAt,
                        authors[p.UpdatedById]
                    ))
                    .ToList(),
                spaces
                    .Select(s => new HomeSpace(
                        s.Space.Key,
                        s.Space.Key.ToLowerInvariant(),
                        s.Space.Name,
                        s.Space.Visibility,
                        s.Role!.Value,
                        counts.GetValueOrDefault(s.Space.Id),
                        s.Space.Members.Count
                    ))
                    .ToList(),
                counts.Values.Sum()
            )
        );
    }
}

internal sealed class HomeEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app) => GetHome.Map(app.MapGroup("").WithTags("Home").RequireAuthorization());
}
