using Mediator;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using SddWiki.Api.Features.Account;
using SddWiki.Domain.Accounts;

namespace SddWiki.Api.Security.Oidc;

/// <summary>
/// After the provider signed the person in: our own decision (existing account, new read-only account, link waiting
/// for an admin, or refusal), then our own session cookie - the provider's tokens are not kept.
/// </summary>
internal static partial class OidcEvents
{
    public static async Task TokenValidatedAsync(TokenValidatedContext context)
    {
        var principal = context.Principal!;
        var issuer = context.SecurityToken.Issuer ?? principal.FindFirst("iss")?.Value ?? "";
        // Entra: "oid" is the stable id of the person in the tenant; everyone else: "sub"
        var subject = principal.FindFirst("oid")?.Value ?? principal.FindFirst("sub")?.Value ?? "";
        var email = principal.FindFirst("email")?.Value ?? principal.FindFirst("preferred_username")?.Value;
        var login = new ExternalLogin(issuer, subject, email, principal.FindFirst("name")?.Value, principal.FindFirst("tid")?.Value);

        var http = context.HttpContext;
        var sender = http.RequestServices.GetRequiredService<ISender>();
        var command = new SignInWithProvider.Command(
            login,
            http.Request.Headers.UserAgent.ToString(),
            http.Connection.RemoteIpAddress?.ToString()
        );
        var result = await sender.Send(command, http.RequestAborted);

        context.HandleResponse();
        if (result.TryGet(out var outcome, out _) && outcome.Ticket is { } ticket)
        {
            await SessionCookie.SignInAsync(http, ticket);
            http.Response.Redirect(LocalOrRoot(context.Properties?.RedirectUri));
            return;
        }

        var code = result.TryGet(out var refused, out var failure) ? refused.Refusal?.Code : failure.Problems[0].Code;
        http.Response.Redirect($"{OidcScheme.SignInPage}?error={Uri.EscapeDataString(code ?? "auth.oidc_failed")}");
    }

    public static Task RemoteFailureAsync(RemoteFailureContext context)
    {
        var log = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("SddWiki.Oidc");
        log.ExternalSignInFailed(context.Failure);
        context.HandleResponse();
        context.Response.Redirect($"{OidcScheme.SignInPage}?error=auth.oidc_failed");
        return Task.CompletedTask;
    }

    /// <summary>Only a path on this site: an open redirect would let a link send people elsewhere after signing in.</summary>
    public static string LocalOrRoot(string? url) =>
        url is { Length: > 0 }
        && url[0] == '/'
        && !url.StartsWith("//", StringComparison.Ordinal)
        && !url.StartsWith("/\\", StringComparison.Ordinal)
            ? url
            : "/";

    [LoggerMessage(Level = LogLevel.Warning, Message = "External sign-in failed at the provider or on the way back.")]
    private static partial void ExternalSignInFailed(this ILogger logger, Exception? exception);
}
