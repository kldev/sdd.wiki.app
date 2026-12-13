using Microsoft.EntityFrameworkCore;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

public sealed record PersonRef(Guid Id, string Login, string FullName);

public sealed record LinkRef(string SpaceKey, string Path, string? Title, Guid? PageId);

/// <summary>A page as the page screen shows it: the newest version's text, who wrote it, links in and broken links out.</summary>
public sealed record PageDetail(
    Guid Id,
    string SpaceKey,
    string Path,
    string Title,
    string? Summary,
    IReadOnlyList<string> Tags,
    int Version,
    int Size,
    DateTimeOffset UpdatedAt,
    PersonRef UpdatedBy,
    string Content,
    SpaceRole MyRole,
    IReadOnlyList<LinkRef> LinkedFrom,
    IReadOnlyList<LinkRef> BrokenLinks
);

/// <summary>The page with its space, the person and their role in that space.</summary>
internal sealed record PageAccess(Page Page, Space Space, User Me, SpaceRole Role);

internal static class PageViews
{
    public static Failure NotFound() => Fail.NotFound(new Problem("page.not_found", null, "There is no such page."));

    extension(WikiDbContext db)
    {
        /// <summary>
        /// The live page by id with the person's role in its space: 404 when it is gone or its space is hidden from
        /// them (a page id must not reveal a Members space), 403 when their role is below <paramref name="needed"/>.
        /// </summary>
        public async Task<Result<PageAccess>> PageForAsync(Guid pageId, Guid userId, SpaceRole needed, CancellationToken ct)
        {
            var page = await db.Pages.Include(p => p.Links).SingleOrDefaultAsync(p => p.Id == pageId && p.DeletedAt == null, ct);
            if (page is null)
                return NotFound();
            var space = await db.Spaces.Include(s => s.Members).SingleAsync(s => s.Id == page.SpaceId, ct);
            var me = await db.Users.SingleAsync(u => u.Id == userId, ct);
            if (SpaceAccess.RoleOf(space, me) is null)
                return NotFound();
            return SpaceAccess.Require(space, me, needed).Map(role => new PageAccess(page, space, me, role));
        }

        public async Task<string> CurrentContentAsync(Page page, CancellationToken ct) =>
            await db.PageVersions.Where(v => v.PageId == page.Id && v.Number == page.CurrentVersion).Select(v => v.Content).SingleAsync(ct);

        /// <summary>True when a live page or an empty folder already uses the path (case does not matter).</summary>
        public Task<bool> PagePathTakenAsync(Guid spaceId, string path, Guid? except, CancellationToken ct)
        {
            var key = ContentPath.Key(path);
            return db.Pages.AnyAsync(p => p.SpaceId == spaceId && p.PathKey == key && p.DeletedAt == null && p.Id != except, ct);
        }

        /// <summary>Empty-folder entries above a page that just got there are no longer needed.</summary>
        public async Task DropFoldersAboveAsync(Guid spaceId, string pagePath, CancellationToken ct)
        {
            var keys = new List<string>();
            var folder = ContentPath.Parent(pagePath);
            while (folder.Length > 0)
            {
                keys.Add(ContentPath.Key(folder));
                folder = ContentPath.Parent(folder);
            }
            var folders = await db.Folders.Where(f => f.SpaceId == spaceId && keys.Contains(f.PathKey)).ToListAsync(ct);
            db.Folders.RemoveRange(folders);
        }

        public async Task<PageDetail> PageDetailAsync(PageAccess access, CancellationToken ct)
        {
            var (page, space, me, role) = access;
            var content = await db.CurrentContentAsync(page, ct);
            var author = await db.Users.AsNoTracking().SingleAsync(u => u.Id == page.UpdatedById, ct);
            return new PageDetail(
                page.Id,
                space.Key,
                page.Path,
                page.Title,
                page.Summary,
                page.Tags,
                page.CurrentVersion,
                page.Size,
                page.UpdatedAt,
                new PersonRef(author.Id, author.Login, author.FullName),
                content,
                role,
                await db.LinkedFromAsync(space.Key, page, me, ct),
                await db.BrokenLinksAsync(page, me, ct)
            );
        }

        /// <summary>Pages linking here, without those in spaces the reader cannot see.</summary>
        private async Task<List<LinkRef>> LinkedFromAsync(string spaceKey, Page page, User me, CancellationToken ct)
        {
            var sources = await (
                from link in db.PageLinks.AsNoTracking()
                join source in db.Pages.AsNoTracking() on link.PageId equals source.Id
                where link.TargetSpaceKey == spaceKey && link.TargetPathKey == page.PathKey && source.DeletedAt == null
                select source
            ).ToListAsync(ct);
            var spaces = await db.VisibleSpacesAsync(sources.Select(s => s.SpaceId), me, ct);
            return sources
                .Where(s => spaces.ContainsKey(s.SpaceId))
                .Select(s => new LinkRef(spaces[s.SpaceId], s.Path, s.Title, s.Id))
                .OrderBy(l => l.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>Links to pages that do not exist (in spaces the reader can see; others are not checked).</summary>
        private async Task<List<LinkRef>> BrokenLinksAsync(Page page, User me, CancellationToken ct)
        {
            if (page.Links.Count == 0)
                return [];
            var keys = page.Links.Select(l => l.TargetSpaceKey).Distinct().ToList();
            var targetSpaces = await db.Spaces.AsNoTracking().Include(s => s.Members).Where(s => keys.Contains(s.Key)).ToListAsync(ct);
            var visible = targetSpaces.Where(s => SpaceAccess.RoleOf(s, me) is not null).ToDictionary(s => s.Key, s => s.Id);
            var pathKeys = page.Links.Select(l => l.TargetPathKey).Distinct().ToList();
            var spaceIds = visible.Values.ToList();
            var existing = (
                await db
                    .Pages.AsNoTracking()
                    .Where(p => spaceIds.Contains(p.SpaceId) && pathKeys.Contains(p.PathKey) && p.DeletedAt == null)
                    .Select(p => new { p.SpaceId, p.PathKey })
                    .ToListAsync(ct)
            ).ToHashSet();
            var knownKeys = targetSpaces.Select(s => s.Key).ToHashSet();
            return page
                .Links.Where(l =>
                    !knownKeys.Contains(l.TargetSpaceKey) // no such space at all
                    || (
                        visible.TryGetValue(l.TargetSpaceKey, out var id)
                        && !existing.Contains(new { SpaceId = id, PathKey = l.TargetPathKey })
                    )
                )
                .Select(l => new LinkRef(l.TargetSpaceKey, l.TargetPath, null, null))
                .ToList();
        }

        /// <summary>The keys of the given spaces that the person may see.</summary>
        private async Task<Dictionary<Guid, string>> VisibleSpacesAsync(IEnumerable<Guid> spaceIds, User me, CancellationToken ct)
        {
            var ids = spaceIds.Distinct().ToList();
            var spaces = await db.Spaces.AsNoTracking().Include(s => s.Members).Where(s => ids.Contains(s.Id)).ToListAsync(ct);
            return spaces.Where(s => SpaceAccess.RoleOf(s, me) is not null).ToDictionary(s => s.Id, s => s.Key);
        }

        /// <summary>Saves now so that a concurrent save of the same version becomes page.version_conflict, not a 500.</summary>
        public async Task<Result<Done>> SaveVersionAsync(int baseVersion, CancellationToken ct)
        {
            try
            {
                await db.SaveChangesAsync(ct);
                return Done.Value;
            }
            catch (DbUpdateException)
            {
                // the concurrency token (current_version) or the version's primary key: someone was faster
                return Page.VersionConflict(baseVersion);
            }
        }
    }
}
