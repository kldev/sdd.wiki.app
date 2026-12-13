using SddWiki.Api.Security;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>GET /api/me - the signed-in person; also allowed on a temporary password, so the front knows to ask for a new one.</summary>
public static class GetMe
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Account.Get, Endpoint)
            .RequireAuthorization(WikiPolicies.SignedIn)
            .WithName("Get me")
            .WithSummary("The signed-in person");

    private static async Task<Results<Ok<Profile>, UnauthorizedHttpResult>> Endpoint(WikiDbContext db, CurrentUser me, CancellationToken ct)
    {
        var profile = await db.ProfileAsync(me.UserId, ct);
        return profile is null ? TypedResults.Unauthorized() : TypedResults.Ok(profile);
    }
}
