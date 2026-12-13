using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

public sealed record VersionItem(
    int Number,
    string Note,
    PersonRef Author,
    DateTimeOffset CreatedAt,
    VersionOrigin Origin,
    int? RestoredFrom
);

public sealed record VersionDetail(
    int Number,
    string Note,
    PersonRef Author,
    DateTimeOffset CreatedAt,
    VersionOrigin Origin,
    string Content
);

public sealed record DiffResponse(int From, int To, IReadOnlyList<DiffLine> Lines);

/// <summary>
/// GET /api/pages/{pageId}/versions (newest first), GET .../versions/{number} (one version's text) and
/// GET /api/pages/{pageId}/diff?from=&amp;to= (line by line, computed when asked).
/// </summary>
public static class PageHistory
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(ApiEndpoints.Pages.Versions, Versions).WithName("Get page versions").WithSummary("History of a page");
        group.MapGet(ApiEndpoints.Pages.Version, Version).WithName("Get page version").WithSummary("One version's text");
        group.MapGet(ApiEndpoints.Pages.Diff, Diff).WithName("Compare page versions").WithSummary("Line-by-line difference");
    }

    private static async Task<Results<Ok<List<VersionItem>>, ProblemResult>> Versions(
        Guid pageId,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        if (!(await db.PageForAsync(pageId, me.UserId, SpaceRole.Reader, ct)).TryGet(out _, out var failure))
            return ProblemResult.From(failure);
        var versions = await (
            from version in db.PageVersions.AsNoTracking()
            join author in db.Users.AsNoTracking() on version.AuthorId equals author.Id
            where version.PageId == pageId
            orderby version.Number descending
            select new VersionItem(
                version.Number,
                version.Note,
                new PersonRef(author.Id, author.Login, author.FullName),
                version.CreatedAt,
                version.Origin,
                version.RestoredFrom
            )
        ).ToListAsync(ct);
        return TypedResults.Ok(versions);
    }

    private static async Task<Results<Ok<VersionDetail>, ProblemResult>> Version(
        Guid pageId,
        int number,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        if (!(await db.PageForAsync(pageId, me.UserId, SpaceRole.Reader, ct)).TryGet(out _, out var failure))
            return ProblemResult.From(failure);
        var version = await (
            from v in db.PageVersions.AsNoTracking()
            join author in db.Users.AsNoTracking() on v.AuthorId equals author.Id
            where v.PageId == pageId && v.Number == number
            select new VersionDetail(
                v.Number,
                v.Note,
                new PersonRef(author.Id, author.Login, author.FullName),
                v.CreatedAt,
                v.Origin,
                v.Content
            )
        ).SingleOrDefaultAsync(ct);
        return version is null ? ProblemResult.From(VersionNotFound(number)) : TypedResults.Ok(version);
    }

    private static async Task<Results<Ok<DiffResponse>, ProblemResult>> Diff(
        Guid pageId,
        [Description("The older version.")] int from,
        [Description("The newer version.")] int to,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        if (!(await db.PageForAsync(pageId, me.UserId, SpaceRole.Reader, ct)).TryGet(out _, out var failure))
            return ProblemResult.From(failure);
        var texts = await db
            .PageVersions.AsNoTracking()
            .Where(v => v.PageId == pageId && (v.Number == from || v.Number == to))
            .ToDictionaryAsync(v => v.Number, v => v.Content, ct);
        if (!texts.TryGetValue(from, out var before))
            return ProblemResult.From(VersionNotFound(from));
        if (!texts.TryGetValue(to, out var after))
            return ProblemResult.From(VersionNotFound(to));
        return TypedResults.Ok(new DiffResponse(from, to, LineDiff.Compare(before, after)));
    }

    internal static Failure VersionNotFound(int number) =>
        Fail.NotFound(new Problem("page.version_not_found", null, $"The page has no version {number}."));
}
