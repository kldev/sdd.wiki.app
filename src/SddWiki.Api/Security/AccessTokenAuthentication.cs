using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SddWiki.Api.Common.Http;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Security;

/// <summary>
/// "Authorization: Bearer sddw_…" - a personal access token, for the MCP endpoint only. The token must be active and its
/// owner's account active; the person gets exactly their own rights, as on the screen.
/// </summary>
public sealed class AccessTokenAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    WikiDbContext db,
    TimeProvider clock
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "access-token";

    /// <summary>Marks a principal that signed in with a token (not with the session cookie).</summary>
    public const string TokenIdClaim = "sddwiki:token";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();
        var secret = header["Bearer ".Length..].Trim();
        if (!PersonalAccessToken.LooksLikeToken(secret))
            return AuthenticateResult.Fail("Not a personal access token.");

        var now = clock.GetUtcNow();
        var hash = PersonalAccessToken.HashOf(secret);
        var token = await db.PersonalAccessTokens.SingleOrDefaultAsync(t => t.Hash == hash, Context.RequestAborted);
        if (token is null || !token.IsActive(now))
            return AuthenticateResult.Fail("The token is unknown, revoked or expired.");
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == token.UserId, Context.RequestAborted);
        if (user is null || user.Status != UserStatus.Active)
            return AuthenticateResult.Fail("The account of this token is not active.");

        if (token.Touch(now))
            await db.SaveChangesAsync(Context.RequestAborted);

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Login),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(TokenIdClaim, token.Id.ToString()),
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        return ProblemResult
            .Unauthorized(new Problem("auth.token_required", null, "Send a personal access token: Authorization: Bearer sddw_…"))
            .ExecuteAsync(Context);
    }
}
