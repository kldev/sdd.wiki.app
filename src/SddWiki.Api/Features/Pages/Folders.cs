using System.ComponentModel;
using Mediator;
using Microsoft.EntityFrameworkCore;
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

/// <summary>
/// POST /api/spaces/{spaceKey}/folders {"path"} - 201, an empty folder (Editor).
/// DELETE /api/spaces/{spaceKey}/folders?path= - 204, the folder with every page in it (Admin of the space).
/// </summary>
public static class Folders
{
    public sealed record Request(string? Path);

    public sealed record CreateCommand(Guid ActorId, string SpaceKey, string? Path) : ICommand<Result<string>>;

    public sealed record DeleteCommand(Guid ActorId, string SpaceKey, string? Path) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group)
    {
        group.MapPost(ApiEndpoints.Spaces.Folders, Create).WithName("Create folder").WithSummary("New empty folder");
        group.MapDelete(ApiEndpoints.Spaces.Folders, Delete).WithName("Delete folder").WithSummary("Delete a folder and its pages");
    }

    private static async Task<Results<Created, ProblemResult>> Create(
        string spaceKey,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new CreateCommand(me.UserId, spaceKey, request.Path), ct);
        return result.TryGet(out var path, out var failure)
            ? TypedResults.Created(ApiEndpoints.Spaces.FolderOf(spaceKey, path))
            : ProblemResult.From(failure);
    }

    private static async Task<Results<NoContent, ProblemResult>> Delete(
        string spaceKey,
        [Description("Folder path inside the space.")] string path,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new DeleteCommand(me.UserId, spaceKey, path), ct)).ToNoContent();

    public sealed class CreateHandler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<CreateCommand, Result<string>>
    {
        public async ValueTask<Result<string>> Handle(CreateCommand command, CancellationToken cancellationToken)
        {
            var access = await db.SpaceWithRoleAsync(command.SpaceKey, command.ActorId, SpaceRole.Editor, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;
            if (!Folder.Create(found.Space.Id, command.Path, clock.GetUtcNow()).TryGet(out var folder, out failure))
                return failure;

            var spaceId = found.Space.Id;
            var prefix = folder.PathKey + "/";
            var exists =
                await db.Folders.AnyAsync(
                    f => f.SpaceId == spaceId && (f.PathKey == folder.PathKey || f.PathKey.StartsWith(prefix)),
                    cancellationToken
                )
                || await db.Pages.AnyAsync(
                    p => p.SpaceId == spaceId && p.DeletedAt == null && p.PathKey.StartsWith(prefix),
                    cancellationToken
                );
            if (exists)
                return Fail.Conflict(new Problem("folder.exists", "/path", $"The folder {folder.Path} already exists."));

            db.Folders.Add(folder);
            await db.DropFoldersAboveAsync(spaceId, folder.Path + "/x.md", cancellationToken);
            audit.Record(command.ActorId, AuditKind.Edit, $"{found.Space.Key.ToLowerInvariant()}/{folder.Path}/", "folder created");
            return folder.Path;
        }
    }

    public sealed class DeleteHandler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<DeleteCommand, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(DeleteCommand command, CancellationToken cancellationToken)
        {
            var access = await db.SpaceWithRoleAsync(command.SpaceKey, command.ActorId, SpaceRole.Admin, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;
            if (!ContentPath.Folder(command.Path).TryGet(out var path, out failure))
                return failure;

            var spaceId = found.Space.Id;
            var key = ContentPath.Key(path);
            var prefix = key + "/";
            var pages = await db
                .Pages.Include(p => p.Links)
                .Where(p => p.SpaceId == spaceId && p.DeletedAt == null && p.PathKey.StartsWith(prefix))
                .ToListAsync(cancellationToken);
            var folders = await db
                .Folders.Where(f => f.SpaceId == spaceId && (f.PathKey == key || f.PathKey.StartsWith(prefix)))
                .ToListAsync(cancellationToken);
            if (pages.Count == 0 && folders.Count == 0)
                return Fail.NotFound(new Problem("folder.not_found", null, $"There is no folder {path}."));

            var now = clock.GetUtcNow();
            foreach (var page in pages)
                page.Delete(now);
            db.Folders.RemoveRange(folders);
            audit.Record(
                command.ActorId,
                AuditKind.Edit,
                $"{found.Space.Key.ToLowerInvariant()}/{path}/",
                $"folder deleted with {pages.Count} page(s)"
            );
            return Done.Value;
        }
    }
}
