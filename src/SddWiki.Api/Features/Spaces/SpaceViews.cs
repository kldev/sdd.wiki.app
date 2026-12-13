using Microsoft.EntityFrameworkCore;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>A space on the list: what the person sees of it and their role in it.</summary>
public sealed record SpaceItem(
    string Key,
    string Path,
    string Name,
    string? Description,
    SpaceVisibility Visibility,
    DateTimeOffset? ArchivedAt,
    int MemberCount,
    SpaceRole MyRole
);

/// <summary>A member as the space screen shows it; a disabled or locked account stays listed without access.</summary>
public sealed record SpaceMemberItem(Guid UserId, string Login, string FullName, SpaceRole Role, UserStatus Status, DateTimeOffset AddedAt);

public sealed record SpaceDetail(SpaceItem Space, IReadOnlyList<SpaceMemberItem> Members);

internal static class SpaceViews
{
    extension(Space space)
    {
        public SpaceItem ToItem(SpaceRole myRole) =>
            new(
                space.Key,
                space.Key.ToLowerInvariant(),
                space.Name,
                space.Description,
                space.Visibility,
                space.ArchivedAt,
                space.Members.Count,
                myRole
            );
    }

    extension(WikiDbContext db)
    {
        /// <summary>The space by its key with members, and the person asking (status and role from the database).</summary>
        public async Task<(Space? Space, User Me)> SpaceForAsync(string key, Guid userId, CancellationToken ct)
        {
            var normalized = Space.NormalizeKey(key);
            var space = await db.Spaces.Include(s => s.Members).SingleOrDefaultAsync(s => s.Key == normalized, ct);
            var me = await db.Users.SingleAsync(u => u.Id == userId, ct);
            return (space, me);
        }

        /// <summary>The space with the person's role in it: 404 when they may not see it, 403 below <paramref name="needed"/>.</summary>
        public async Task<Result<(Space Space, User Me, SpaceRole Role)>> SpaceWithRoleAsync(
            string key,
            Guid userId,
            SpaceRole needed,
            CancellationToken ct
        )
        {
            var (space, me) = await db.SpaceForAsync(key, userId, ct);
            if (space is null)
                return SpaceAccess.NotFound(key);
            return SpaceAccess.Require(space, me, needed).Map(role => (space, me, role));
        }

        public async Task<SpaceDetail> SpaceDetailAsync(Space space, SpaceRole myRole, CancellationToken ct)
        {
            var ids = space.Members.Select(m => m.UserId).ToList();
            var people = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
            var members = space
                .Members.Select(m =>
                {
                    var user = people[m.UserId];
                    return new SpaceMemberItem(m.UserId, user.Login, user.FullName, m.Role, user.Status, m.AddedAt);
                })
                .OrderByDescending(m => m.Role)
                .ThenBy(m => m.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new SpaceDetail(space.ToItem(myRole), members);
        }
    }
}
