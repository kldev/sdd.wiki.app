using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Security;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Notifications;

/// <summary>
/// Writes notifications next to the change they tell about, in the same unit of work: the command's SaveChanges stores
/// both or neither. Only active accounts are told, never the person who acted.
/// </summary>
internal static class Notify
{
    public static string SpecLink(string spaceKey, string specKey) =>
        $"/specs?space={Uri.EscapeDataString(spaceKey)}&spec={Uri.EscapeDataString(specKey)}";

    public static string SpaceLink(string spaceKey) => $"/docs/{Uri.EscapeDataString(spaceKey.ToLowerInvariant())}";

    public static string PhaseName(SpecPhase phase) => phase.ToString().ToLowerInvariant();

    extension(WikiDbContext db)
    {
        /// <param name="text">Title and body from the actor's name (with "via MCP" when an agent acted).</param>
        public async Task NotifyAsync(
            IEnumerable<Guid> recipients,
            Guid actorId,
            NotificationKind kind,
            Func<string, (string Title, string Body)> text,
            string link,
            DateTimeOffset now,
            CancellationToken ct
        )
        {
            var wanted = recipients.Where(id => id != actorId).Distinct().ToList();
            if (wanted.Count == 0)
                return;
            var active = await db
                .Users.AsNoTracking()
                .Where(u => wanted.Contains(u.Id) && u.Status == UserStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(ct);
            if (active.Count == 0)
                return;
            var actor = await db.Users.AsNoTracking().Where(u => u.Id == actorId).Select(u => u.FullName).SingleAsync(ct);
            var (title, body) = text(ChangeOrigin.Current == ChangeSource.Mcp ? $"{actor} (via MCP)" : actor);
            foreach (var id in active)
                if (Notification.For(id, actorId, kind, title, body, link, now) is { } notification)
                    db.Notifications.Add(notification);
        }
    }
}
