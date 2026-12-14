using System.ComponentModel;
using ModelContextProtocol.Server;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Search;
using SddWiki.Api.Security;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Mcp;

/// <summary>Wiki pages for an agent, read only: search, the tree of a space and one page as stored.</summary>
[McpServerToolType]
public sealed class PageTools(CurrentUser me, WikiDbContext db)
{
    [
        McpServerTool(Name = "search_pages", ReadOnly = true),
        Description(
            "Full-text search in the pages you can see (title, path, summary and text); every word must match as the start of a word. Answers path, title and a snippet."
        )
    ]
    public async Task<List<SearchHit>> Search(
        [Description("What to look for, e.g. \"helm limits\".")] string query,
        [Description("Only this space (its key).")] string? space = null,
        [Description("At most this many results, 1-50 (default 20).")] int? limit = null,
        CancellationToken ct = default
    ) => McpResults.Value(await SearchPages.Endpoint(query, space, null, limit, me, db, ct));

    [McpServerTool(Name = "list_pages", ReadOnly = true), Description("Folders and pages of a space, flat and sorted by path.")]
    public async Task<List<TreeNode>> List([Description("Space key, e.g. IT.")] string space, CancellationToken ct) =>
        McpResults.Value(await GetTree.Endpoint(space, me, db, ct));

    [
        McpServerTool(Name = "read_page", ReadOnly = true),
        Description("One page with its Markdown text (front matter included), version and links.")
    ]
    public async Task<PageDetail> Read(
        [Description("Space key, e.g. IT.")] string space,
        [Description("Path inside the space, e.g. kubernetes/requests-and-limits.md.")] string path,
        CancellationToken ct
    ) => McpResults.Value(await GetPage.ByPath(space, path, me, db, ct));
}
