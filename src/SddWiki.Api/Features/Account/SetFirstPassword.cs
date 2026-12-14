using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>
/// POST /api/me/first-password {"newPassword"} - after signing in with a temporary password; 204 and a fresh cookie
/// without the "must change password" flag. A password breaking the rules = 400 with every broken rule.
/// </summary>
public static class SetFirstPassword
{
    public sealed record Request(string? NewPassword);

    public sealed record Command(Guid UserId, Guid SessionId, string? NewPassword) : ICommand<Result<SessionTicket>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Account.FirstPassword, Endpoint)
            .RequireAuthorization(WikiPolicies.SignedIn)
            .WithName("Set first password")
            .WithSummary("Replace the temporary password with an own one");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Request? request,
        HttpContext http,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(me.UserId, me.SessionId, request?.NewPassword), ct);
        if (!result.TryGet(out var ticket, out var failure))
            return ProblemResult.From(failure);
        await SessionCookie.SignInAsync(http, ticket);
        return TypedResults.NoContent();
    }

    public sealed class Handler(WikiDbContext db, PasswordPolicy policy, IPasswordHasher hasher, TimeProvider clock, AuditLog audit)
        : ICommandHandler<Command, Result<SessionTicket>>
    {
        public async ValueTask<Result<SessionTicket>> Handle(Command command, CancellationToken cancellationToken)
        {
            var user = await db.Users.FindAsync([command.UserId], cancellationToken);
            var session = await db.Sessions.FindAsync([command.SessionId], cancellationToken);
            if (user is null || session is null)
                return Fail.NotFound(new Problem("account.not_found", null, "The account no longer exists."));

            return user.SetFirstPassword(command.NewPassword, policy, hasher, clock.GetUtcNow())
                .Map(_ =>
                {
                    audit.Record(user.Id, AuditKind.Account, $"user {user.Login}", "set own password at the first sign-in");
                    return Done.Value;
                })
                .Map(_ => new SessionTicket(user.Id, session.Id, session.Persistent, session.ExpiresAt, MustChangePassword: false));
        }
    }
}
