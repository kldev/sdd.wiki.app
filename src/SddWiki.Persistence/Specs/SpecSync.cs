using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Content;
using SddWiki.Domain.Specs;

namespace SddWiki.Persistence.Specs;

/// <summary>
/// Keeps specs in step with their pages. Every command that writes pages calls <see cref="SyncSpecsAsync"/> with the
/// paths it touched (both paths of a move); pages outside a spec folder cost nothing. It runs inside the command's
/// transaction, so a page and its spec change together or not at all. Used by the API page commands and by the
/// Migrator demo seed (Development only), so both create specs the same way.
/// </summary>
public static class SpecSync
{
    extension(WikiDbContext db)
    {
        public async Task SyncSpecsAsync(
            Guid spaceId,
            IEnumerable<string> pagePaths,
            Guid actorId,
            DateTimeOffset now,
            CancellationToken ct
        )
        {
            var folders = pagePaths.Select(SpecFiles.FolderOf).OfType<string>().DistinctBy(f => f.ToLowerInvariant()).ToList();
            if (folders.Count == 0)
                return;

            // the page changes first, so the queries below read them
            await db.SaveChangesAsync(ct);
            foreach (var folder in folders)
                await db.SyncSpecAsync(spaceId, folder, actorId, now, ct);
        }

        private async Task SyncSpecAsync(Guid spaceId, string folder, Guid actorId, DateTimeOffset now, CancellationToken ct)
        {
            var folderKey = ContentPath.Key(folder);
            var fileKeys = SpecFiles.All.Select(f => $"{folderKey}/{f}").ToList();
            var pages = await db
                .Pages.AsNoTracking()
                .Where(p => p.SpaceId == spaceId && p.DeletedAt == null && fileKeys.Contains(p.PathKey))
                .Select(p => new
                {
                    p.PathKey,
                    p.Content,
                    p.UpdatedById,
                })
                .ToListAsync(ct);
            string? Text(string file) => pages.SingleOrDefault(p => p.PathKey == $"{folderKey}/{file}")?.Content;

            var spec = await db
                .Specs.Include(s => s.Requirements)
                .Include(s => s.Tasks)
                .Include(s => s.Approvals)
                .SingleOrDefaultAsync(s => s.SpaceId == spaceId && s.FolderKey == folderKey, ct);
            if (spec is null)
            {
                if (pages.Count == 0)
                    return;
                // two folders SPEC-07-a and SPEC-07-b: the first one is the spec, the other stays plain pages
                var key = SpecFiles.KeyOf(folder);
                if (await db.Specs.AnyAsync(s => s.SpaceId == spaceId && s.Key == key, ct))
                    return;
                var requirementsPage = pages.SingleOrDefault(p => p.PathKey == $"{folderKey}/{SpecFiles.Requirements}");
                spec = Spec.Create(spaceId, folder, requirementsPage?.UpdatedById ?? actorId, now);
                db.Specs.Add(spec);
            }

            var tasks = Text(SpecFiles.Tasks);
            var logins = SpecParser.Tasks(tasks ?? "").Select(t => t.OwnerLogin).OfType<string>().Distinct().ToList();
            var accounts =
                logins.Count == 0
                    ? []
                    : await db.Users.AsNoTracking().Where(u => logins.Contains(u.Login)).ToDictionaryAsync(u => u.Login, u => u.Id, ct);
            spec.Sync(Text(SpecFiles.Requirements), tasks, Text(SpecFiles.Design) is not null, accounts, now);
        }
    }
}
