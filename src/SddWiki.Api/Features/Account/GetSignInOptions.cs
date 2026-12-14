using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>
/// GET /api/auth/options - what the sign-in page shows: the external provider's button, if it is on, and the
/// password rule of this installation (the "set your password" form checks it as you type).
/// </summary>
public static class GetSignInOptions
{
    public sealed record Response(bool ExternalEnabled, string? ExternalDisplayName, int PasswordMinLength);

    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Auth.Options, Endpoint).AllowAnonymous().WithName("Get sign-in options").WithSummary("Ways to sign in");

    private static async Task<Ok<Response>> Endpoint(WikiDbContext db, PasswordPolicy policy, CancellationToken ct)
    {
        var settings = await db.OidcSettings.AsNoTracking().SingleOrDefaultAsync(ct);
        return TypedResults.Ok(
            settings is { Enabled: true, IsConfigured: true }
                ? new Response(true, settings.DisplayName, policy.MinLength)
                : new Response(false, null, policy.MinLength)
        );
    }
}
