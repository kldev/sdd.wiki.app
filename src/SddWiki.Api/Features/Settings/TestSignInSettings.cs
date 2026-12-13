using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Settings;

/// <summary>
/// POST /api/settings/sign-in/test {"authority"} - reads the provider's discovery document and checks that its issuer
/// is the authority (a typo or a tenant name instead of its id shows here, not at the first sign-in). Without an
/// authority tests the saved one and records the successful test.
/// </summary>
public static class TestSignInSettings
{
    public const string HttpClientName = "oidc-discovery";

    public sealed record Request(string? Authority);

    public sealed record Response(bool Ok, string Authority, string? Issuer, string Message);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Settings.SignInTest, Endpoint)
            .WithName("Test sign-in settings")
            .WithSummary("Check the provider's discovery document");

    private static async Task<Ok<Response>> Endpoint(
        Request? request,
        WikiDbContext db,
        IHttpClientFactory http,
        TimeProvider clock,
        CancellationToken ct
    )
    {
        var settings = await db.OidcSettings.SingleOrDefaultAsync(ct);
        var authority = (request?.Authority ?? settings?.Authority ?? "").Trim().TrimEnd('/');
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return TypedResults.Ok(new Response(false, authority, null, "Enter the authority as an http(s) address."));

        var response = await ReadIssuerAsync(http.CreateClient(HttpClientName), authority, ct);
        var savedTested = response.Ok && settings is not null && settings.Authority == authority && request?.Authority is null;
        if (savedTested)
        {
            settings!.Tested(clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }
        return TypedResults.Ok(response);
    }

    private static async Task<Response> ReadIssuerAsync(HttpClient client, string authority, CancellationToken ct)
    {
        try
        {
            using var answer = await client.GetAsync($"{authority}/.well-known/openid-configuration", ct);
            if (!answer.IsSuccessStatusCode)
                return new Response(false, authority, null, $"The provider answered {(int)answer.StatusCode}: check the authority.");

            using var document = await JsonDocument.ParseAsync(await answer.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var issuer = document.RootElement.TryGetProperty("issuer", out var value) ? value.GetString()?.TrimEnd('/') : null;
            return issuer == authority
                ? new Response(true, authority, issuer, "The provider answered and its issuer matches.")
                : new Response(false, authority, issuer, $"The provider's issuer is {issuer}: use it as the authority.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new Response(false, authority, null, "The provider did not answer with a discovery document.");
        }
    }
}
