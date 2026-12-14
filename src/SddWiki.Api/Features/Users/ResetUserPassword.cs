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
/// POST /api/users/{userId}/reset-password - 200 with a new temporary password, shown this once. Unlocks the account
/// and ends its sessions: whoever knew the old password is signed out.
/// </summary>
public static class ResetUserPassword
{
    public sealed record Response(string TemporaryPassword);

    public sealed record Command(Guid ActorId, Guid UserId) : ICommand<Result<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Users.ResetPassword, Endpoint)
            .WithName("Reset user password")
            .WithSummary("New temporary password, sessions end");

    private static async Task<Results<Ok<Response>, ProblemResult>> Endpoint(
        Guid userId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, userId), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, IPasswordHasher hasher, TimeProvider clock, AuditLog audit)
        : ICommandHandler<Command, Result<Response>>
    {
        public async ValueTask<Result<Response>> Handle(Command command, CancellationToken cancellationToken)
        {
            if (!(await db.ActorAndTargetAsync(command.ActorId, command.UserId, cancellationToken)).TryGet(out var pair, out var failure))
                return failure;
            var now = clock.GetUtcNow();
            var temporaryPassword = TemporaryPassword.Generate();
            var reset = UserAdministration
                .CheckManages(pair.Actor, pair.Target)
                .Then(_ => pair.Target.ResetPassword(temporaryPassword, hasher, now));
            if (!reset.TryGet(out _, out failure))
                return failure;

            await db.EndSessionsAsync(pair.Target.Id, now, cancellationToken);
            audit.Record(
                command.ActorId,
                AuditKind.Account,
                $"user {pair.Target.Login}",
                "password reset to a temporary one, sessions ended"
            );
            return new Response(temporaryPassword);
        }
    }
}
