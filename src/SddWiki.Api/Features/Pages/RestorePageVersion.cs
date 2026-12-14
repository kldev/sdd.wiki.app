using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

/// <summary>POST /api/pages/{pageId}/versions/{number}/restore - 200 with the new version (Editor); history stays whole.</summary>
public static class RestorePageVersion
{
    public sealed record Command(Guid AuthorId, Guid PageId, int Number) : ICommand<Result<SavePage.Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Pages.Restore, Endpoint)
            .WithName("Restore page version")
            .WithSummary("Make an older version the newest");

    private static async Task<Results<Ok<SavePage.Response>, ProblemResult>> Endpoint(
        Guid pageId,
        int number,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, pageId, number), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<SavePage.Response>>
    {
        public async ValueTask<Result<SavePage.Response>> Handle(Command command, CancellationToken cancellationToken)
        {
            var access = await db.PageForAsync(command.PageId, command.AuthorId, SpaceRole.Editor, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;
            var old = await db
                .PageVersions.AsNoTracking()
                .SingleOrDefaultAsync(v => v.PageId == command.PageId && v.Number == command.Number, cancellationToken);
            if (old is null)
                return PageHistory.VersionNotFound(command.Number);

            var baseVersion = found.Page.CurrentVersion;
            var restored = found.Page.Restore(old, found.Space.Key, command.AuthorId, clock.GetUtcNow());
            if (!restored.TryGet(out var version, out failure))
                return failure;
            db.PageVersions.Add(version);
            if (!(await db.SaveVersionAsync(baseVersion, cancellationToken)).TryGet(out _, out failure))
                return failure;
            audit.Record(
                command.AuthorId,
                AuditKind.Edit,
                $"{found.Space.Key.ToLowerInvariant()}/{found.Page.Path}",
                $"v{command.Number} restored as v{version.Number}"
            );
            return new SavePage.Response(version.Number, true);
        }
    }
}
