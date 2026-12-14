using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Features.Pages;
using SddWiki.Domain.Backups;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Backups;

/// <summary>
/// Brings one space back to its state in a backup, through the domain: every page that differs gets a new version
/// (origin BackupRestore, so the history before stays), pages made since are deleted (they stay in the safety
/// backup), deleted ones come back, members are matched by login. Accounts, passwords and specs are not touched.
/// Runs inside the caller's transaction.
/// </summary>
internal static class SpaceRestore
{
    public static async Task<RestoreSummary> ApplyAsync(
        WikiDbContext db,
        BackupSpace from,
        Guid actorId,
        string note,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var space = await db.Spaces.Include(s => s.Members).SingleOrDefaultAsync(s => s.Key == from.Key, ct);
        if (space is null)
        {
            // deleted since (only an empty space can be deleted): made again, the person restoring is its admin
            space = Space.Create(from.Key, from.Name, from.Description, from.Visibility, actorId, now).TryGet(out var made, out var failure)
                ? made
                : throw new InvalidOperationException(string.Join(" ", failure.Problems.Select(p => p.Detail)));
            db.Spaces.Add(space);
            await db.SaveChangesAsync(ct);
        }
        else
            space.Update(from.Name, from.Description, from.Visibility);
        if (space.ArchivedAt is not null)
            space.Restore(); // pages are written below; archived again at the end when the backup says so

        var (members, skipped) = await MembersAsync(db, space, from, actorId, now, ct);

        var pages = await db.Pages.Include(p => p.Links).Where(p => p.SpaceId == space.Id && p.DeletedAt == null).ToListAsync(ct);
        var wanted = from.Pages.Where(p => p.DeletedAt is null).ToList();
        var wantedIds = wanted.Select(p => p.Id).ToHashSet();
        var removed = 0;
        foreach (var page in pages.Where(p => !wantedIds.Contains(p.Id)))
        {
            page.Delete(now);
            removed++;
        }
        await db.SaveChangesAsync(ct); // frees their paths before pages come back there

        int restored = 0,
            created = 0,
            unchanged = 0;
        foreach (var target in wanted)
        {
            var edit = new PageEdit(target.Content, note, actorId, now, VersionOrigin.BackupRestore);
            var page = pages.SingleOrDefault(p => p.Id == target.Id && !p.IsDeleted);
            if (page is null)
            {
                if (await db.PagePathTakenAsync(space.Id, target.Path, null, ct))
                    continue; // another live page restored to this path already
                var made = Page.Create(space.Id, space.Key, target.Path, edit);
                if (!made.TryGet(out var pair, out _))
                    continue;
                db.Pages.Add(pair.Page);
                db.PageVersions.Add(pair.Version);
                await db.DropFoldersAboveAsync(space.Id, pair.Page.Path, ct);
                created++;
                continue;
            }
            var moved =
                page.Path != target.Path
                && !await db.PagePathTakenAsync(space.Id, target.Path, page.Id, ct)
                && page.Move(target.Path).TryGet(out _, out _);
            var saved = page.Save(page.CurrentVersion, page.Content, space.Key, edit);
            if (saved.TryGet(out var outcome, out _) && outcome.NewVersion is { } version)
            {
                db.PageVersions.Add(version);
                restored++;
            }
            else if (moved)
                restored++;
            else
                unchanged++;
        }
        await db.SaveChangesAsync(ct);

        foreach (var path in from.Folders)
            if (Folder.Create(space.Id, path, now).TryGet(out var folder, out _))
            {
                var prefix = folder.PathKey + "/";
                var exists =
                    await db.Folders.AnyAsync(
                        f => f.SpaceId == space.Id && (f.PathKey == folder.PathKey || f.PathKey.StartsWith(prefix)),
                        ct
                    ) || await db.Pages.AnyAsync(p => p.SpaceId == space.Id && p.DeletedAt == null && p.PathKey.StartsWith(prefix), ct);
                if (!exists)
                    db.Folders.Add(folder);
            }

        if (from.ArchivedAt is not null)
            space.Archive(now);
        return new RestoreSummary(restored, created, removed, unchanged, members, skipped);
    }

    private static async Task<(int Set, int Skipped)> MembersAsync(
        WikiDbContext db,
        Space space,
        BackupSpace from,
        Guid actorId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var logins = from.Members.Select(m => m.Login).ToList();
        var people = await db.Users.Where(u => logins.Contains(u.Login)).ToDictionaryAsync(u => u.Login, u => u.Id, ct);
        var kept = new HashSet<Guid>();
        int set = 0,
            skipped = 0;
        // admins first, so the "last admin" rule never blocks a later change
        foreach (var member in from.Members.OrderByDescending(m => m.Role))
        {
            if (!people.TryGetValue(member.Login, out var userId))
            {
                skipped++;
                continue;
            }
            if (space.SetMember(userId, member.Role, actorId, now).TryGet(out _, out _))
            {
                kept.Add(userId);
                set++;
            }
        }
        foreach (var extra in space.Members.Where(m => !kept.Contains(m.UserId)).Select(m => m.UserId).ToList())
            space.RemoveMember(extra); // the last admin stays when the backup's admins have no accounts any more
        return (set, skipped);
    }
}
