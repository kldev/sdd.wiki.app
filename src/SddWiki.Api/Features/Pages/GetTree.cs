using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Security;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

public enum TreeNodeKind
{
    Folder,
    Page,
}

/// <summary>One node of the space's tree, flat and sorted by path; the client nests them by path.</summary>
public sealed record TreeNode(string Path, TreeNodeKind Kind, string Name, string? Title, Guid? PageId, DateTimeOffset? UpdatedAt);

/// <summary>GET /api/spaces/{spaceKey}/tree - folders and pages of the space (folders from page paths and empty folders).</summary>
public static class GetTree
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Spaces.Tree, Endpoint).WithName("Get tree").WithSummary("Folders and pages of a space");

    internal static async Task<Results<Ok<List<TreeNode>>, ProblemResult>> Endpoint(
        string spaceKey,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.SpaceWithRoleAsync(spaceKey, me.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);

        var spaceId = access.Space.Id;
        var pages = await db
            .Pages.AsNoTracking()
            .Where(p => p.SpaceId == spaceId && p.DeletedAt == null)
            .Select(p => new
            {
                p.Id,
                p.Path,
                p.Title,
                p.UpdatedAt,
            })
            .ToListAsync(ct);
        var emptyFolders = await db.Folders.AsNoTracking().Where(f => f.SpaceId == spaceId).Select(f => f.Path).ToListAsync(ct);

        var folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in pages.Select(p => ContentPath.Parent(p.Path)).Concat(emptyFolders))
            for (var folder = path; folder.Length > 0; folder = ContentPath.Parent(folder))
                folders.TryAdd(folder, folder);

        var nodes = folders
            .Values.Select(f => new TreeNode(f, TreeNodeKind.Folder, ContentPath.FileName(f), null, null, null))
            .Concat(pages.Select(p => new TreeNode(p.Path, TreeNodeKind.Page, ContentPath.FileName(p.Path), p.Title, p.Id, p.UpdatedAt)))
            .OrderBy(n => n.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return TypedResults.Ok(nodes);
    }
}
