using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>GET /api/spaces/{spaceKey} - the space with its members; 404 for a Members space the person is not in.</summary>
public static class GetSpace
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Spaces.ByKey, Endpoint).WithName("Get space").WithSummary("A space with its members");

    private static async Task<Results<Ok<SpaceDetail>, ProblemResult>> Endpoint(
        string spaceKey,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.SpaceWithRoleAsync(spaceKey, current.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);
        return TypedResults.Ok(await db.SpaceDetailAsync(access.Space, access.Role, ct));
    }
}
