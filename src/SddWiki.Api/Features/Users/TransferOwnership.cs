using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>POST /api/users/{userId}/transfer-ownership - 204; only the owner: the account becomes Owner, the old owner Admin.</summary>
public static class TransferOwnership
{
    public sealed record Command(Guid OwnerId, Guid UserId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Users.TransferOwnership, Endpoint)
            .WithName("Transfer ownership")
            .WithSummary("Hand the owner role to another account");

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
            if (!(await db.ActorAndTargetAsync(command.OwnerId, command.UserId, cancellationToken)).TryGet(out var pair, out var failure))
                return failure;
            var transferred = UserAdministration.TransferOwnership(pair.Actor, pair.Target, clock.GetUtcNow());
            if (transferred.IsFailure)
                return transferred;

            // the unique "single owner" index is checked row by row and EF may save the two rows in any order:
            // the old owner steps down in the database first, the transaction then saves the new owner
            await db
                .Users.Where(u => u.Id == pair.Actor.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, GlobalRole.Admin), cancellationToken);
            audit.Record(
                command.OwnerId,
                AuditKind.Permission,
                $"user {pair.Target.Login}",
                $"ownership handed over by {pair.Actor.Login}, who is now an Admin"
            );
            return Done.Value;
        }
    }
}
