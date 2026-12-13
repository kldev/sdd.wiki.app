using System.Security.Claims;

namespace SddWiki.Api.Security;

/// <summary>The signed-in person of this request, read from the cookie claims (already checked against wiki.sessions).</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal Principal =>
        accessor.HttpContext?.User ?? throw new InvalidOperationException("CurrentUser is used outside of a request.");

    public Guid UserId => Guid.Parse(Principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw NotSignedIn());

    public Guid SessionId => Guid.Parse(Principal.FindFirstValue(SessionCookie.SessionIdClaim) ?? throw NotSignedIn());

    private static InvalidOperationException NotSignedIn() =>
        new("No signed-in user: the endpoint must require authorization before reading CurrentUser.");
}
