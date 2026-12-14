using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>POST /api/users/{userId}/unlock - 204; the account signs in again with its own password.</summary>
public static class UnlockUser
{
    public sealed record Command(Guid ActorId, Guid UserId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Users.Unlock, Endpoint).WithName("Unlock user").WithSummary("Unlock after too many wrong passwords");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid userId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, userId), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken) =>
            (await db.ActorAndTargetAsync(command.ActorId, command.UserId, cancellationToken)).Then(pair =>
                UserAdministration
                    .CheckManages(pair.Actor, pair.Target)
                    .Then(_ => pair.Target.Unlock())
                    .Map(done =>
                    {
                        audit.Record(command.ActorId, AuditKind.Account, $"user {pair.Target.Login}", "unlocked");
                        return done;
                    })
            );
    }
}
