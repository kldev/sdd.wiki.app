using System.Data.Common;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Security.Oidc;

/// <summary>
/// Builds the OpenIdConnect handler's options from wiki.oidc_settings. ASP.NET keeps the built options until
/// <see cref="Reset"/> drops them - called after the admin saves the settings, so a change works without a restart.
/// </summary>
public sealed class OidcOptionsSetup(
    IServiceScopeFactory scopes,
    OidcSecretProtector secrets,
    IConfiguration configuration,
    IOptionsMonitorCache<OpenIdConnectOptions> cache
) : IConfigureNamedOptions<OpenIdConnectOptions>
{
    // until an admin configures a provider the handler still needs valid options (it is asked about every request path)
    private const string NotConfiguredAuthority = "https://oidc.not-configured.invalid";

    public void Configure(string? name, OpenIdConnectOptions options)
    {
        if (name != OidcScheme.Name)
            return;

        var settings = Load();
        var configured = settings is { IsConfigured: true };

        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.CallbackPath = OidcScheme.CallbackPath;
        options.Authority = configured ? settings!.Authority : NotConfiguredAuthority;
        options.ClientId = configured ? settings!.ClientId : "not-configured";
        options.ClientSecret = configured ? secrets.Unprotect(settings!.ClientSecretProtected) : null;
        options.ResponseType = OpenIdConnectResponseType.Code;
        // the provider sends the browser back with a plain GET, so the Lax correlation cookies come along
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        // the way back is a top-level GET (response mode query): Lax cookies come along, and plain http works locally
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.NonceCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.MapInboundClaims = false;
        options.SaveTokens = false;
        options.GetClaimsFromUserInfoEndpoint = false;
        options.RequireHttpsMetadata = configuration.GetValue("Oidc:RequireHttpsMetadata", true);
        options.Scope.Clear();
        foreach (var scopeName in configured ? settings!.Scopes : OidcSettings.DefaultScopes)
            options.Scope.Add(scopeName);
        options.TokenValidationParameters.NameClaimType = "name";
        options.Events = new OpenIdConnectEvents
        {
            OnTokenValidated = OidcEvents.TokenValidatedAsync,
            OnRemoteFailure = OidcEvents.RemoteFailureAsync,
        };
    }

    public void Configure(OpenIdConnectOptions options) => Configure(Options.DefaultName, options);

    private volatile bool _loadFailed;

    /// <summary>
    /// The settings row, or null. A database that is not reachable or not migrated yet gives the placeholder options
    /// and a mark, so <see cref="RetryIfLoadFailed"/> builds them again on a later request instead of keeping them.
    /// </summary>
    private OidcSettings? Load()
    {
        try
        {
            using var scope = scopes.CreateScope();
            var settings = scope.ServiceProvider.GetRequiredService<WikiDbContext>().OidcSettings.AsNoTracking().SingleOrDefault();
            _loadFailed = false;
            return settings;
        }
        catch (DbException)
        {
            _loadFailed = true;
            return null;
        }
    }

    /// <summary>Called on every request before authentication: a cheap check, a reload only after a failed load.</summary>
    public void RetryIfLoadFailed()
    {
        if (_loadFailed)
            Reset();
    }

    /// <summary>Drop the built options: the next request builds them again from the database.</summary>
    public void Reset() => cache.TryRemove(OidcScheme.Name);
}
