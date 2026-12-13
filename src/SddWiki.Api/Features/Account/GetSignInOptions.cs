using Microsoft.EntityFrameworkCore;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>GET /api/auth/options - what the sign-in page shows: the external provider's button, if it is on.</summary>
public static class GetSignInOptions
{
    public sealed record Response(bool ExternalEnabled, string? ExternalDisplayName);

    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Auth.Options, Endpoint).AllowAnonymous().WithName("Get sign-in options").WithSummary("Ways to sign in");

    private static async Task<Ok<Response>> Endpoint(WikiDbContext db, CancellationToken ct)
    {
        var settings = await db.OidcSettings.AsNoTracking().SingleOrDefaultAsync(ct);
        return TypedResults.Ok(
            settings is { Enabled: true, IsConfigured: true } ? new Response(true, settings.DisplayName) : new Response(false, null)
        );
    }
}
