using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>GET /api/users/link-requests - OIDC sign-ins waiting to be linked to a local account with the same e-mail.</summary>
public static class GetLinkRequests
{
    public sealed record Item(Guid Id, Guid UserId, string Login, string FullName, string Email, string Issuer, DateTimeOffset RequestedAt);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Users.LinkRequests, Endpoint)
            .WithName("Get link requests")
            .WithSummary("Identities waiting to be linked");

    private static async Task<Ok<List<Item>>> Endpoint(WikiDbContext db, CancellationToken ct)
    {
        var items = await (
            from request in db.AccountLinkRequests.AsNoTracking()
            join user in db.Users on request.UserId equals user.Id
            where request.Status == LinkRequestStatus.Pending
            orderby request.RequestedAt
            select new Item(request.Id, user.Id, user.Login, user.FullName, request.Email, request.Issuer, request.RequestedAt)
        ).ToListAsync(ct);
        return TypedResults.Ok(items);
    }
}
