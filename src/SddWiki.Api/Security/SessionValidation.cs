using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Security;

/// <summary>
/// Runs on every request with the cookie: the session must still be active and the account neither locked nor disabled.
/// Otherwise the cookie is dropped and the request goes on as anonymous (401 on protected endpoints).
/// </summary>
public static class SessionValidation
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal is null || !Guid.TryParse(principal.FindFirst(SessionCookie.SessionIdClaim)?.Value, out var sessionId))
        {
            await RejectAsync(context);
            return;
        }

        var services = context.HttpContext.RequestServices;
        var db = services.GetRequiredService<WikiDbContext>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var ct = context.HttpContext.RequestAborted;

        var session = await db.Sessions.SingleOrDefaultAsync(s => s.Id == sessionId, ct);
        var status = session is null
            ? null
            : await db.Users.Where(u => u.Id == session.UserId).Select(u => (UserStatus?)u.Status).FirstOrDefaultAsync(ct);
        if (session is null || !session.IsActive(now) || status is null or UserStatus.Locked or UserStatus.Disabled)
        {
            await RejectAsync(context);
            return;
        }

        if (session.Touch(now))
            await db.SaveChangesAsync(ct);
    }

    private static Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        return SessionCookie.SignOutAsync(context.HttpContext);
    }
}
