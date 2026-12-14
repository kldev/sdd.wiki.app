using System.ComponentModel;
using System.IO.Compression;
using System.Text;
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
/// GET /api/pages/{pageId}/download - the newest version as a .md file.
/// GET /api/spaces/{spaceKey}/download?folder= - the newest versions of every page under the folder (or the whole space)
/// as a .zip with the folder structure. Readers may download.
/// </summary>
public static class Downloads
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(ApiEndpoints.Pages.Download, Page).WithName("Download page").WithSummary("A page as a .md file");
        group.MapGet(ApiEndpoints.Spaces.Download, Folder).WithName("Download folder").WithSummary("A folder or a space as a .zip");
    }

    private static async Task<Results<FileContentHttpResult, ProblemResult>> Page(
        Guid pageId,
        CurrentUser me,
        WikiDbContext db,
        AuditLog audit,
        CancellationToken ct
    )
    {
        var found = await db.PageForAsync(pageId, me.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);
        await audit.RecordNowAsync(
            me.UserId,
            AuditKind.Download,
            $"{access.Space.Key.ToLowerInvariant()}/{access.Page.Path}",
            $"v{access.Page.CurrentVersion} as .md",
            ct
        );
        return TypedResults.File(
            Encoding.UTF8.GetBytes(access.Page.Content),
            "text/markdown; charset=utf-8",
            ContentPath.FileName(access.Page.Path)
        );
    }

    private static async Task<Results<FileContentHttpResult, ProblemResult>> Folder(
        string spaceKey,
        [Description("Folder inside the space; omitted: the whole space.")] string? folder,
        CurrentUser me,
        WikiDbContext db,
        AuditLog audit,
        CancellationToken ct
    )
    {
        var found = await db.SpaceWithRoleAsync(spaceKey, me.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);
        var path = ContentPath.Normalize(folder);
        if (path.Length > 0 && !ContentPath.Folder(path, "/folder").TryGet(out path, out failure))
            return ProblemResult.From(failure);

        var spaceId = access.Space.Id;
        var prefix = path.Length == 0 ? "" : ContentPath.Key(path) + "/";
        var pages = await db
            .Pages.AsNoTracking()
            .Where(p => p.SpaceId == spaceId && p.DeletedAt == null && p.PathKey.StartsWith(prefix))
            .OrderBy(p => p.Path)
            .Select(p => new { p.Path, p.Content })
            .ToListAsync(ct);
        if (path.Length > 0 && pages.Count == 0)
            return ProblemResult.From(Fail.NotFound(new Problem("folder.not_found", null, $"There are no pages in {path}.")));

        using var buffer = new MemoryStream();
        await using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var page in pages)
            {
                var entry = zip.CreateEntry(path.Length == 0 ? page.Path : page.Path[(path.Length + 1)..], CompressionLevel.Optimal);
                await using var stream = await entry.OpenAsync(ct);
                await stream.WriteAsync(Encoding.UTF8.GetBytes(page.Content), ct);
            }
        }
        var name =
            path.Length == 0 ? access.Space.Key.ToLowerInvariant() : $"{access.Space.Key.ToLowerInvariant()}-{path.Replace('/', '-')}";
        await audit.RecordNowAsync(
            me.UserId,
            AuditKind.Download,
            $"{access.Space.Key.ToLowerInvariant()}/{path}".TrimEnd('/') + "/",
            $"{pages.Count} page(s) as .zip",
            ct
        );
        return TypedResults.File(buffer.ToArray(), "application/zip", name + ".zip");
    }
}
