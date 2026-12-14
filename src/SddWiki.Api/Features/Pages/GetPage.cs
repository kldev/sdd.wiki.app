using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Security;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

/// <summary>
/// GET /api/spaces/{spaceKey}/page?path=... (how the browser opens a page) and GET /api/pages/{pageId}: the newest
/// version with "Linked from" and broken links.
/// </summary>
public static class GetPage
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(ApiEndpoints.Spaces.PageByPath, ByPath).WithName("Get page by path").WithSummary("A page by its path");
        group.MapGet(ApiEndpoints.Pages.ById, ById).WithName("Get page").WithSummary("A page by its id");
    }

    internal static async Task<Results<Ok<PageDetail>, ProblemResult>> ByPath(
        string spaceKey,
        [Description("Path inside the space, e.g. specs/SPEC-07-courier-route/design.md.")] string path,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.SpaceWithRoleAsync(spaceKey, me.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);
        var key = ContentPath.Key(ContentPath.Normalize(path));
        var page = await db
            .Pages.Include(p => p.Links)
            .SingleOrDefaultAsync(p => p.SpaceId == access.Space.Id && p.PathKey == key && p.DeletedAt == null, ct);
        if (page is null)
            return ProblemResult.From(PageViews.NotFound());
        return TypedResults.Ok(await db.PageDetailAsync(new PageAccess(page, access.Space, access.Me, access.Role), ct));
    }

    private static async Task<Results<Ok<PageDetail>, ProblemResult>> ById(
        Guid pageId,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.PageForAsync(pageId, me.UserId, SpaceRole.Reader, ct);
        return found.TryGet(out var access, out var failure)
            ? TypedResults.Ok(await db.PageDetailAsync(access, ct))
            : ProblemResult.From(failure);
    }
}
