using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Security;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>GET /api/me/sessions - the own active sessions, the most recently used first; "current" marks this device.</summary>
public static class GetSessions
{
    public sealed record Item(
        Guid Id,
        SignInMethod Method,
        string Device,
        string IpAddress,
        DateTimeOffset CreatedAt,
        DateTimeOffset LastSeenAt,
        DateTimeOffset ExpiresAt,
        bool Current
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Account.Sessions, Endpoint)
            .RequireAuthorization()
            .WithName("Get my sessions")
            .WithSummary("Own active sessions");

    private static async Task<Ok<List<Item>>> Endpoint(WikiDbContext db, CurrentUser me, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var sessionId = me.SessionId;
        var items = await db
            .Sessions.AsNoTracking()
            .Where(s => s.UserId == me.UserId && s.EndedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => new Item(s.Id, s.Method, s.Device, s.IpAddress, s.CreatedAt, s.LastSeenAt, s.ExpiresAt, s.Id == sessionId))
            .ToListAsync(ct);
        return TypedResults.Ok(items);
    }
}
