using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

/// <summary>
/// POST /api/pages/{pageId}/move {"newPath"} - 204 (Editor). Same id, all versions; links of other pages to the old
/// path stay and show up as broken there.
/// </summary>
public static class MovePage
{
    public sealed record Request(string? NewPath);

    public sealed record Command(Guid ActorId, Guid PageId, string? NewPath) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Pages.Move, Endpoint).WithName("Move page").WithSummary("Rename or move a page");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid pageId,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, pageId, request.NewPath), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var access = await db.PageForAsync(command.PageId, command.ActorId, SpaceRole.Editor, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;
            var page = found.Page;
            var from = page.Path;
            if (!page.Move(command.NewPath).TryGet(out _, out failure))
                return failure;
            if (await db.PagePathTakenAsync(page.SpaceId, page.Path, page.Id, cancellationToken))
                return Fail.Conflict(new Problem("page.path_taken", "/newPath", $"There is already a page {page.Path}."));
            await db.DropFoldersAboveAsync(page.SpaceId, page.Path, cancellationToken);
            var space = found.Space.Key.ToLowerInvariant();
            audit.Record(command.ActorId, AuditKind.Edit, $"{space}/{page.Path}", $"moved from {space}/{from}");
            return Done.Value;
        }
    }
}
