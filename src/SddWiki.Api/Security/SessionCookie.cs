using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace SddWiki.Api.Security;

/// <summary>What the cookie says about the session it belongs to; the row in wiki.sessions stays the source of truth.</summary>
public sealed record SessionTicket(Guid UserId, Guid SessionId, bool Persistent, DateTimeOffset ExpiresAt, bool MustChangePassword);

/// <summary>
/// The sign-in cookie: it carries only the user id, the session id and the "must change password" flag. Every request
/// checks the session row (<see cref="SessionValidation"/>), so ending a session or disabling an account works at once.
/// </summary>
public static class SessionCookie
{
    public const string Name = "sddwiki_session";
    public const string SessionIdClaim = "sid";
    public const string MustChangePasswordClaim = "must_change_password";

    public static Task SignInAsync(HttpContext http, SessionTicket ticket)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, ticket.UserId.ToString()), new(SessionIdClaim, ticket.SessionId.ToString())];
        if (ticket.MustChangePassword)
            claims.Add(new Claim(MustChangePasswordClaim, "true"));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        var properties = new AuthenticationProperties
        {
            // persistent: the cookie outlives the browser; otherwise it ends with it (the session row ends after 12 h anyway)
            IsPersistent = ticket.Persistent,
            ExpiresUtc = ticket.ExpiresAt,
            AllowRefresh = false,
        };
        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, properties);
    }

    public static Task SignOutAsync(HttpContext http) => http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
}
