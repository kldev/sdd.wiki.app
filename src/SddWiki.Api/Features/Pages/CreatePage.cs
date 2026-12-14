using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

/// <summary>POST /api/spaces/{spaceKey}/pages {"path","content","note"} - 201 with the page at version 1 (Editor).</summary>
public static class CreatePage
{
    public sealed record Request(string? Path, string? Content, string? Note);

    public sealed record Command(Guid AuthorId, string SpaceKey, Request Page) : ICommand<Result<Guid>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Spaces.Pages, Endpoint).WithName("Create page").WithSummary("New page");

    private static async Task<Results<Created<PageDetail>, ProblemResult>> Endpoint(
        string spaceKey,
        Request request,
        CurrentUser me,
        ISender sender,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(me.UserId, spaceKey, request), ct);
        if (!result.TryGet(out var pageId, out var failure))
            return ProblemResult.From(failure);
        var created = await db.PageForAsync(pageId, me.UserId, SpaceRole.Reader, ct);
        return created.TryGet(out var access, out failure)
            ? TypedResults.Created(ApiEndpoints.Pages.Of(pageId), await db.PageDetailAsync(access, ct))
            : ProblemResult.From(failure);
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Guid>>
    {
        public async ValueTask<Result<Guid>> Handle(Command command, CancellationToken cancellationToken)
        {
            var access = await db.SpaceWithRoleAsync(command.SpaceKey, command.AuthorId, SpaceRole.Editor, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;

            var request = command.Page;
            var edit = new PageEdit(request.Content, request.Note, command.AuthorId, clock.GetUtcNow());
            var created = Page.Create(found.Space.Id, found.Space.Key, request.Path, edit);
            if (!created.TryGet(out var pair, out failure))
                return failure;
            if (await db.PagePathTakenAsync(found.Space.Id, pair.Page.Path, null, cancellationToken))
                return Fail.Conflict(new Problem("page.path_taken", "/path", $"There is already a page {pair.Page.Path}."));

            db.Pages.Add(pair.Page);
            db.PageVersions.Add(pair.Version);
            await db.DropFoldersAboveAsync(found.Space.Id, pair.Page.Path, cancellationToken);
            audit.Record(command.AuthorId, AuditKind.Edit, $"{found.Space.Key.ToLowerInvariant()}/{pair.Page.Path}", "created v1");
            return pair.Page.Id;
        }
    }
}
