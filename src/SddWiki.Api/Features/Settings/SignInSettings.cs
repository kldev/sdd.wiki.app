using SddWiki.Api.Security.Oidc;
using SddWiki.Domain.Accounts;

namespace SddWiki.Api.Features.Settings;

/// <summary>The "Sign-in" screen: OIDC settings without the secret, and the callback address to paste into the provider.</summary>
public sealed record SignInSettings(
    bool Enabled,
    string DisplayName,
    string Authority,
    string ClientId,
    bool HasClientSecret,
    DateTimeOffset? ClientSecretSavedAt,
    IReadOnlyList<string> Scopes,
    IReadOnlyList<string> AllowedDomains,
    bool AutoProvision,
    DateTimeOffset? LastTestedAt,
    string CallbackUrl
)
{
    public static SignInSettings From(OidcSettings settings, HttpRequest request) =>
        new(
            settings.Enabled,
            settings.DisplayName,
            settings.Authority,
            settings.ClientId,
            settings.ClientSecretProtected is not null,
            settings.ClientSecretSavedAt,
            settings.Scopes,
            settings.AllowedDomains,
            settings.AutoProvision,
            settings.LastTestedAt,
            $"{request.Scheme}://{request.Host}{request.PathBase}{OidcScheme.CallbackPath}"
        );
}
