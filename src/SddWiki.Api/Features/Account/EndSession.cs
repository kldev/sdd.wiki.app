using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>
/// DELETE /api/me/sessions/{sessionId} - signs another own device out at once (its next request is anonymous); 204.
/// This device signs out with POST /api/auth/sign-out.
/// </summary>
public static class EndSession
{
    public sealed record Command(Guid UserId, Guid CurrentSessionId, Guid SessionId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete(ApiEndpoints.Account.SessionById, Endpoint)
            .RequireAuthorization()
            .WithName("End my session")
            .WithSummary("Sign out another own device");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid sessionId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, me.SessionId, sessionId), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            if (command.SessionId == command.CurrentSessionId)
                return Fail.Conflict(new Problem("session.current", null, "This is the session you are using - sign out instead."));

            var now = clock.GetUtcNow();
            // someone else's session answers like a missing one: ids of other people's sessions are not confirmed
            var session = await db.Sessions.SingleOrDefaultAsync(
                s => s.Id == command.SessionId && s.UserId == command.UserId,
                cancellationToken
            );
            if (session is null || !session.IsActive(now))
                return Fail.NotFound(new Problem("session.not_found", null, "There is no such active session."));

            session.End(now);
            return Done.Value;
        }
    }
}
