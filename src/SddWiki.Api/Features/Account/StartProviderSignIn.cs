using System.ComponentModel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security.Oidc;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>
/// GET /api/auth/external?returnUrl=/docs - sends the browser to the OIDC provider (302); back on /signin-oidc it
/// gets our session and lands on returnUrl (only a path on this site). 404 when external sign-in is off.
/// </summary>
public static class StartProviderSignIn
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Auth.External, Endpoint)
            .AllowAnonymous()
            .WithName("Start external sign-in")
            .WithSummary("Redirect to the OIDC provider");

    private static async Task<Results<ChallengeHttpResult, ProblemResult>> Endpoint(
        [Description("Path to open after signing in.")] string? returnUrl,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var settings = await db.OidcSettings.AsNoTracking().SingleOrDefaultAsync(ct);
        if (settings is not { Enabled: true, IsConfigured: true })
            return ProblemResult.From(
                Fail.NotFound(new Problem("auth.oidc_disabled", null, "Signing in with an external provider is turned off."))
            );

        var properties = new AuthenticationProperties { RedirectUri = OidcEvents.LocalOrRoot(returnUrl) };
        return TypedResults.Challenge(properties, [OidcScheme.Name]);
    }
}
