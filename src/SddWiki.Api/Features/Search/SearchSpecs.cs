using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;
using SddWiki.Persistence.Configurations;

namespace SddWiki.Api.Features.Search;

public sealed record SpecSearchHit(
    Guid SpecId,
    string SpaceKey,
    string SpaceName,
    string Key,
    string Title,
    SpecPhase Phase,
    IReadOnlyList<SnippetPart> Snippet,
    DateTimeOffset UpdatedAt
);

/// <summary>
/// GET /api/search/specs?q=&amp;space=&amp;limit= - specs whose key, title, summary, requirements, criteria, tasks or design
/// contain every word (as a prefix), best first: a match in the title counts more than one in the requirements, and
/// that more than one in a task or the design. Only spaces the person may see, as for pages.
/// </summary>
public static class SearchSpecs
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Search.Specs, Endpoint).WithName("Search specs").WithSummary("Full-text search in specs");

    internal static async Task<Results<Ok<List<SpecSearchHit>>, ProblemResult>> Endpoint(
        [Description("What to look for; every word must match, as the start of a word.")] string? q,
        [Description("Only this space (its key).")] string? space,
        [Description("At most this many results (1-50, default 20)."), Range(1, 50)] int? limit,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        if (!SearchQuery.Parse(q).TryGet(out var query, out var failure))
            return ProblemResult.From(failure);

        var me = await db.Users.AsNoTracking().SingleAsync(u => u.Id == current.UserId, ct);
        var spaces = (await db.Spaces.AsNoTracking().Include(s => s.Members).ToListAsync(ct))
            .Where(s => SpaceAccess.RoleOf(s, me) is not null)
            .Where(s => space is null || s.Key == Space.NormalizeKey(space))
            .ToDictionary(s => s.Id);
        if (spaces.Count == 0)
            return TypedResults.Ok(new List<SpecSearchHit>());

        var ids = spaces.Keys.ToList();
        var rows = await db
            .Specs.AsNoTracking()
            .Where(s => ids.Contains(s.SpaceId))
            .Where(s => EF.Property<NpgsqlTsVector>(s, SpecConfiguration.SearchVector).Matches(EF.Functions.ToTsQuery("simple", query)))
            .OrderByDescending(s =>
                EF.Property<NpgsqlTsVector>(s, SpecConfiguration.SearchVector).RankCoverDensity(EF.Functions.ToTsQuery("simple", query))
            )
            .ThenByDescending(s => s.UpdatedAt)
            .Take(Math.Clamp(limit ?? 20, 1, 50))
            .Select(s => new
            {
                s.Id,
                s.SpaceId,
                s.Number,
                s.Title,
                s.Phase,
                s.UpdatedAt,
                Snippet = EF
                    .Functions.ToTsQuery("simple", query)
                    .GetResultHeadline(
                        (s.Summary ?? "") + "\n" + s.SearchRequirements + "\n" + s.SearchDetails,
                        $"StartSel={SearchPages.Start}, StopSel={SearchPages.Stop}, MaxWords=30, MinWords=12, MaxFragments=2, FragmentDelimiter=\" … \""
                    ),
            })
            .ToListAsync(ct);

        return TypedResults.Ok(
            rows.Select(r => new SpecSearchHit(
                    r.Id,
                    spaces[r.SpaceId].Key,
                    spaces[r.SpaceId].Name,
                    Spec.KeyOf(r.Number),
                    r.Title,
                    r.Phase,
                    SearchPages.Parts(r.Snippet),
                    r.UpdatedAt
                ))
                .ToList()
        );
    }
}
