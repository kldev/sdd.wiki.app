using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>
/// POST /api/users/{userId}/disable - 204; the account cannot sign in and every session of it ends at once.
/// Accounts are never deleted: pages and the audit keep pointing at the person.
/// </summary>
public static class DisableUser
{
    public sealed record Command(Guid ActorId, Guid UserId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Users.Disable, Endpoint).WithName("Disable user").WithSummary("Block the account, end its sessions");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid userId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, userId), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            if (!(await db.ActorAndTargetAsync(command.ActorId, command.UserId, cancellationToken)).TryGet(out var pair, out var failure))
                return failure;
            var disabled = UserAdministration.CheckManages(pair.Actor, pair.Target).Then(_ => pair.Target.Disable());
            if (disabled.IsFailure)
                return disabled;

            await db.EndSessionsAsync(pair.Target.Id, clock.GetUtcNow(), cancellationToken);
            audit.Record(command.ActorId, AuditKind.Account, $"user {pair.Target.Login}", "disabled, sessions ended");
            return Done.Value;
        }
    }
}
