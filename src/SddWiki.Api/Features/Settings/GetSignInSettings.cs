using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Settings;

/// <summary>GET /api/settings/sign-in - OIDC settings (the secret only as "saved on ...").</summary>
public static class GetSignInSettings
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Settings.SignIn, Endpoint).WithName("Get sign-in settings").WithSummary("External sign-in (OIDC)");

    private static async Task<Ok<SignInSettings>> Endpoint(HttpRequest request, WikiDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var settings = await db.OidcSettings.AsNoTracking().SingleOrDefaultAsync(ct) ?? OidcSettings.Empty(clock.GetUtcNow());
        return TypedResults.Ok(SignInSettings.From(settings, request));
    }
}
