using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;
using SddWiki.Persistence.Configurations;

namespace SddWiki.Api.Features.Search;

/// <summary>A piece of the snippet; Match marks the words that were searched for (the client highlights them).</summary>
public sealed record SnippetPart(string Text, bool Match);

public sealed record SearchHit(
    Guid PageId,
    string SpaceKey,
    string SpaceName,
    string Path,
    string Title,
    IReadOnlyList<string> Tags,
    IReadOnlyList<SnippetPart> Snippet,
    DateTimeOffset UpdatedAt
);

/// <summary>
/// GET /api/search?q=&amp;space=&amp;tag=&amp;limit= - pages whose title, path, summary or text contain every word (as a
/// prefix), best first. Only spaces the person may see; archived ones too (they are readable). The same call serves
/// the Ctrl+K box with a small limit.
/// </summary>
public static class SearchPages
{
    // snippet markers that never appear in Markdown, split into parts here, so no HTML ever comes from the server
    internal const char Start = '\u0002';
    internal const char Stop = '\u0003';

    /// <summary>Front matter at the very start of a page (PostgreSQL regexp: . does not cross lines, so (.|\n) does).</summary>
    private const string FrontMatterPattern = @"^---\r?\n(.|\n)*?\r?\n---\r?\n";

    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Search.Pages, Endpoint).WithName("Search pages").WithSummary("Full-text search");

    internal static async Task<Results<Ok<List<SearchHit>>, ProblemResult>> Endpoint(
        [Description("What to look for; every word must match, as the start of a word.")] string? q,
        [Description("Only this space (its key).")] string? space,
        [Description("Only pages with this tag.")] string? tag,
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
            return TypedResults.Ok(new List<SearchHit>());

        var ids = spaces.Keys.ToList();
        var pages = db.Pages.AsNoTracking().Where(p => ids.Contains(p.SpaceId) && p.DeletedAt == null);
        if (!string.IsNullOrWhiteSpace(tag))
        {
            var wanted = tag.Trim().ToLowerInvariant();
            // "= ANY(tags)" written out: EF does not translate Contains on this array column
            var tagged = db.Pages.FromSql($"SELECT * FROM wiki.pages WHERE {wanted} = ANY (tags)").Select(p => p.Id);
            pages = pages.Where(p => tagged.Contains(p.Id));
        }

        var rows = await pages
            .Where(p => EF.Property<NpgsqlTsVector>(p, PageConfiguration.SearchVector).Matches(EF.Functions.ToTsQuery("simple", query)))
            .OrderByDescending(p =>
                EF.Property<NpgsqlTsVector>(p, PageConfiguration.SearchVector).RankCoverDensity(EF.Functions.ToTsQuery("simple", query))
            )
            .ThenByDescending(p => p.UpdatedAt)
            .Take(Math.Clamp(limit ?? 20, 1, 50))
            .Select(p => new
            {
                p.Id,
                p.SpaceId,
                p.Path,
                p.Title,
                p.Tags,
                p.UpdatedAt,
                Snippet = EF
                    .Functions.ToTsQuery("simple", query)
                    .GetResultHeadline(
                        // the text without its front matter: title and tags are shown apart, "title: ... ---" is noise
                        Regex.Replace(p.Content, FrontMatterPattern, ""),
                        $"StartSel={Start}, StopSel={Stop}, MaxWords=30, MinWords=12, MaxFragments=2, FragmentDelimiter=\" … \""
                    ),
            })
            .ToListAsync(ct);

        return TypedResults.Ok(
            rows.Select(r => new SearchHit(
                    r.Id,
                    spaces[r.SpaceId].Key,
                    spaces[r.SpaceId].Name,
                    r.Path,
                    r.Title,
                    r.Tags,
                    Parts(r.Snippet),
                    r.UpdatedAt
                ))
                .ToList()
        );
    }

    internal static List<SnippetPart> Parts(string headline)
    {
        var parts = new List<SnippetPart>();
        var rest = headline.ReplaceLineEndings(" ");
        while (rest.Length > 0)
        {
            var start = rest.IndexOf(Start);
            if (start < 0)
            {
                parts.Add(new SnippetPart(rest, false));
                break;
            }
            if (start > 0)
                parts.Add(new SnippetPart(rest[..start], false));
            var stop = rest.IndexOf(Stop, start);
            if (stop < 0)
                stop = rest.Length;
            parts.Add(new SnippetPart(rest[(start + 1)..stop], true));
            rest = stop + 1 < rest.Length ? rest[(stop + 1)..] : "";
        }
        return parts;
    }
}

internal sealed class SearchEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Search").RequireAuthorization();
        SearchPages.Map(group);
        SearchSpecs.Map(group);
    }
}
