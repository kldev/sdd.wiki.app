using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

/// <summary>DELETE /api/pages/{pageId} - 204 (Admin of the space). The page disappears; its versions stay in the database.</summary>
public static class DeletePage
{
    public sealed record Command(Guid ActorId, Guid PageId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapDelete(ApiEndpoints.Pages.ById, Endpoint).WithName("Delete page").WithSummary("Delete a page");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid pageId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, pageId), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var access = await db.PageForAsync(command.PageId, command.ActorId, SpaceRole.Admin, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;
            var now = clock.GetUtcNow();
            if (!found.Page.Delete(now).TryGet(out _, out failure))
                return failure;
            audit.Record(
                command.ActorId,
                AuditKind.Edit,
                $"{found.Space.Key.ToLowerInvariant()}/{found.Page.Path}",
                $"deleted at v{found.Page.CurrentVersion}"
            );
            return Done.Value;
        }
    }
}
