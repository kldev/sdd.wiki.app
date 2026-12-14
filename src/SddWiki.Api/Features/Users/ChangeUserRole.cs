using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>PUT /api/users/{userId}/role {"role":"Admin"} - 204. Works from the next request: the role is not in the cookie.</summary>
public static class ChangeUserRole
{
    public sealed record Request(GlobalRole Role);

    public sealed record Command(Guid ActorId, Guid UserId, GlobalRole Role) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Users.Role, Endpoint).WithName("Change user role").WithSummary("Admin or Member");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid userId,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, userId, request.Role), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken) =>
            (await db.ActorAndTargetAsync(command.ActorId, command.UserId, cancellationToken)).Then(pair =>
            {
                var before = pair.Target.Role;
                return UserAdministration
                    .ChangeRole(pair.Actor, pair.Target, command.Role, clock.GetUtcNow())
                    .Map(done =>
                    {
                        audit.Record(
                            command.ActorId,
                            AuditKind.Permission,
                            $"user {pair.Target.Login}",
                            $"instance role {before} → {command.Role}"
                        );
                        return done;
                    });
            });
    }
}
