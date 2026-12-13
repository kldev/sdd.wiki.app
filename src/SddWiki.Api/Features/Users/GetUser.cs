using SddWiki.Api.Common.Http;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>GET /api/users/{userId} - one account.</summary>
public static class GetUser
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Users.ById, Endpoint).WithName("Get user").WithSummary("One account");

    private static async Task<Results<Ok<UserItem>, ProblemResult>> Endpoint(Guid userId, WikiDbContext db, CancellationToken ct) =>
        await db.UserItemAsync(userId, ct) is { } item
            ? TypedResults.Ok(item)
            : ProblemResult.From(Fail.NotFound(new Problem("user.not_found", null, "There is no such account.")));
}
