using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Api.Security.Oidc;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Settings;

/// <summary>
/// PUT /api/settings/sign-in - saves the OIDC settings; works from the next sign-in, no restart. An empty
/// clientSecret keeps the saved one. 200 with the settings.
/// </summary>
public static class UpdateSignInSettings
{
    public sealed record Request(
        bool Enabled,
        string? DisplayName,
        string? Authority,
        string? ClientId,
        string? ClientSecret,
        IReadOnlyList<string>? Scopes,
        IReadOnlyList<string>? AllowedDomains,
        bool AutoProvision
    );

    public sealed record Command(Request Settings) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Settings.SignIn, Endpoint).WithName("Update sign-in settings").WithSummary("Save external sign-in");

    private static async Task<Results<Ok<SignInSettings>, ProblemResult>> Endpoint(
        Request request,
        HttpRequest http,
        ISender sender,
        OidcOptionsSetup oidcOptions,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(request), ct);
        if (!result.TryGet(out _, out var failure))
            return ProblemResult.From(failure);

        oidcOptions.Reset();
        var saved = await db.OidcSettings.AsNoTracking().SingleAsync(ct);
        return TypedResults.Ok(SignInSettings.From(saved, http));
    }

    public sealed class Handler(WikiDbContext db, OidcSecretProtector secrets, TimeProvider clock, CurrentUser current, AuditLog audit)
        : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var now = clock.GetUtcNow();
            var settings = await db.OidcSettings.SingleOrDefaultAsync(cancellationToken);
            if (settings is null)
            {
                settings = OidcSettings.Empty(now);
                db.OidcSettings.Add(settings);
            }

            var request = command.Settings;
            var secret = string.IsNullOrWhiteSpace(request.ClientSecret) ? null : secrets.Protect(request.ClientSecret.Trim());
            var input = new OidcSettingsInput(
                request.Enabled,
                request.DisplayName,
                request.Authority,
                request.ClientId,
                request.Scopes ?? OidcSettings.DefaultScopes,
                request.AllowedDomains,
                request.AutoProvision
            );
            // never the secret itself: only whether a new one was given
            return settings
                .Update(input, secret, now)
                .Map(done =>
                {
                    audit.Record(
                        current.UserId,
                        AuditKind.Settings,
                        "sign-in with a provider (OIDC)",
                        $"{(request.Enabled ? "enabled" : "disabled")}, {request.Authority}, "
                            + $"auto-provision {(request.AutoProvision ? "on" : "off")}"
                            + (secret is null ? "" : ", new client secret")
                    );
                    return done;
                });
        }
    }
}
