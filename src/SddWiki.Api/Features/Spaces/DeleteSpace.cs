using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>DELETE /api/spaces/{spaceKey} - 204 (instance Admin or Owner), only an empty space; one with pages is archived.</summary>
public static class DeleteSpace
{
    public sealed record Command(string SpaceKey, Guid ActorId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete(ApiEndpoints.Spaces.ByKey, Endpoint)
            .RequireAuthorization(WikiPolicies.Admin)
            .WithName("Delete space")
            .WithSummary("Delete an empty space");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(spaceKey, me.UserId), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var (space, _) = await db.SpaceForAsync(command.SpaceKey, command.ActorId, cancellationToken);
            if (space is null)
                return SpaceAccess.NotFound(command.SpaceKey);
            if (
                await db.Pages.AnyAsync(p => p.SpaceId == space.Id && p.DeletedAt == null, cancellationToken)
                || await db.Folders.AnyAsync(f => f.SpaceId == space.Id, cancellationToken)
            )
                return Fail.Conflict(new Problem("space.not_empty", null, "The space has pages or folders: archive it instead."));

            // deleted pages and their versions go with it (cascade)
            db.Spaces.Remove(space);
            audit.Record(command.ActorId, AuditKind.Space, $"space {space.Key}", $"deleted \"{space.Name}\" (it was empty)");
            return Done.Value;
        }
    }
}
