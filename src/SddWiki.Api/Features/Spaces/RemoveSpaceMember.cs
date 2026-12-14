using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Notifications;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>DELETE /api/spaces/{spaceKey}/members/{userId} - 204 (Admin of the space). Never the last Admin.</summary>
public static class RemoveSpaceMember
{
    public sealed record Command(Guid ActorId, string SpaceKey, Guid UserId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete(ApiEndpoints.Spaces.MemberById, Endpoint)
            .WithName("Remove space member")
            .WithSummary("Take the person out of the space");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        Guid userId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, userId), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.SpaceWithRoleAsync(command.SpaceKey, command.ActorId, SpaceRole.Admin, cancellationToken);
            if (!found.TryGet(out var access, out var failure))
                return failure;
            var removed = access.Space.RemoveMember(command.UserId);
            if (removed.TryGet(out _, out _))
            {
                var login = await db.Users.Where(u => u.Id == command.UserId).Select(u => u.Login).SingleOrDefaultAsync(cancellationToken);
                audit.Record(command.ActorId, AuditKind.Permission, $"space {access.Space.Key}: user {login}", "removed from the space");
                var name = access.Space.Name;
                await db.NotifyAsync(
                    [command.UserId],
                    command.ActorId,
                    NotificationKind.SpaceAccess,
                    actor => ($"You were removed from {name}", $"{actor} removed you from {name}."),
                    "/",
                    clock.GetUtcNow(),
                    cancellationToken
                );
            }
            return removed;
        }
    }
}
