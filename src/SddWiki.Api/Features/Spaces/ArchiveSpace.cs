using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>
/// POST /api/spaces/{spaceKey}/archive and .../restore - 204 (Admin of the space or of the instance). Archived: read-only
/// for everybody but instance admins, hidden from the menu, still on the space list.
/// </summary>
public static class ArchiveSpace
{
    public sealed record Command(Guid ActorId, string SpaceKey, bool Archive) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group)
    {
        group
            .MapPost(ApiEndpoints.Spaces.Archive, (string spaceKey, CurrentUser me, ISender sender, CancellationToken ct) =>
                Send(spaceKey, true, me, sender, ct)
            )
            .WithName("Archive space")
            .WithSummary("Make the space read-only");
        group
            .MapPost(ApiEndpoints.Spaces.Restore, (string spaceKey, CurrentUser me, ISender sender, CancellationToken ct) =>
                Send(spaceKey, false, me, sender, ct)
            )
            .WithName("Restore space")
            .WithSummary("Bring an archived space back");
    }

    private static async Task<Results<NoContent, ProblemResult>> Send(
        string spaceKey,
        bool archive,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, archive), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var (space, me) = await db.SpaceForAsync(command.SpaceKey, command.ActorId, cancellationToken);
            if (space is null)
                return SpaceAccess.NotFound(command.SpaceKey);
            return SpaceAccess
                .RequireArchiveManager(space, me)
                .Then(_ => command.Archive ? space.Archive(clock.GetUtcNow()) : space.Restore())
                .Map(done =>
                {
                    audit.Record(
                        command.ActorId,
                        AuditKind.Space,
                        $"space {space.Key}",
                        command.Archive ? "archived (read-only)" : "restored from the archive"
                    );
                    return done;
                });
        }
    }
}
