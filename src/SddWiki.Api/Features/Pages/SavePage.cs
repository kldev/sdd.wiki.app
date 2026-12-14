using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

/// <summary>
/// PUT /api/pages/{pageId} {"baseVersion","content","note"} - 200 with the version now current and whether a new one
/// was made. 409 page.version_conflict when someone saved after baseVersion: nothing is lost, the client shows the
/// newest version next to its text and the person saves again.
/// </summary>
public static class SavePage
{
    public sealed record Request(int BaseVersion, string? Content, string? Note);

    public sealed record Response(int Version, bool Changed);

    public sealed record Command(Guid AuthorId, Guid PageId, Request Edit) : ICommand<Result<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Pages.ById, Endpoint).WithName("Save page").WithSummary("Save a new version");

    private static async Task<Results<Ok<Response>, ProblemResult>> Endpoint(
        Guid pageId,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, pageId, request), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Response>>
    {
        public async ValueTask<Result<Response>> Handle(Command command, CancellationToken cancellationToken)
        {
            var access = await db.PageForAsync(command.PageId, command.AuthorId, SpaceRole.Editor, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;

            var page = found.Page;
            var edit = new PageEdit(command.Edit.Content, command.Edit.Note, command.AuthorId, clock.GetUtcNow());
            var saved = page.Save(command.Edit.BaseVersion, page.Content, found.Space.Key, edit);
            if (!saved.TryGet(out var outcome, out failure))
                return failure;
            if (outcome.NewVersion is null)
                return new Response(page.CurrentVersion, false);

            db.PageVersions.Add(outcome.NewVersion);
            if (!(await db.SaveVersionAsync(command.Edit.BaseVersion, cancellationToken)).TryGet(out _, out failure))
                return failure;
            audit.Record(
                command.AuthorId,
                AuditKind.Edit,
                $"{found.Space.Key.ToLowerInvariant()}/{page.Path}",
                $"v{command.Edit.BaseVersion} → v{page.CurrentVersion}: {command.Edit.Note}"
            );
            return new Response(page.CurrentVersion, true);
        }
    }
}
