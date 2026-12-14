using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Specs;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Notifications;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Notifications;

/// <summary>One notification in the bell; <paramref name="Link"/> is a path in the app.</summary>
public sealed record NotificationItem(
    Guid Id,
    NotificationKind Kind,
    string Title,
    string Body,
    string Link,
    PersonRef? Actor,
    DateTimeOffset CreatedAt,
    bool Read
);

/// <summary>The newest notifications and how many of all are unread.</summary>
public sealed record NotificationList(int Unread, IReadOnlyList<NotificationItem> Items);

public sealed record UnreadCount(int Count);

/// <summary>
/// The signed-in person's notifications (/api/me/notifications): the list, the unread count the bell asks for every
/// minute, mark read (one or all) and delete (one or all). Nobody sees or changes another person's notifications.
/// </summary>
public static class MyNotifications
{
    internal static void Map(RouteGroupBuilder group)
    {
        group
            .MapGet(ApiEndpoints.Account.Notifications, List)
            .RequireAuthorization()
            .WithName("Get my notifications")
            .WithSummary("My notifications");
        group
            .MapGet(ApiEndpoints.Account.NotificationsUnread, Unread)
            .RequireAuthorization()
            .WithName("Get my unread count")
            .WithSummary("How many notifications are unread");
        group
            .MapPost(ApiEndpoints.Account.NotificationRead, MarkRead)
            .RequireAuthorization()
            .WithName("Mark notification read")
            .WithSummary("Mark one notification read");
        group
            .MapPost(ApiEndpoints.Account.NotificationsReadAll, MarkAllRead)
            .RequireAuthorization()
            .WithName("Mark all notifications read")
            .WithSummary("Mark every notification read");
        group
            .MapDelete(ApiEndpoints.Account.NotificationById, Delete)
            .RequireAuthorization()
            .WithName("Delete notification")
            .WithSummary("Delete one notification");
        group
            .MapDelete(ApiEndpoints.Account.Notifications, DeleteAll)
            .RequireAuthorization()
            .WithName("Delete all notifications")
            .WithSummary("Delete every notification");
    }

    private static async Task<Ok<NotificationList>> List(
        [Description("At most this many, newest first (1-100, default 50).")] [Range(1, 100)] int? limit,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var mine = db.Notifications.AsNoTracking().Where(n => n.RecipientId == me.UserId);
        var items = await mine.OrderByDescending(n => n.CreatedAt).Take(limit ?? 50).ToListAsync(ct);
        var unread = await mine.CountAsync(n => n.ReadAt == null, ct);
        var people = await db.PeopleAsync(items.Select(n => n.ActorId).OfType<Guid>(), ct);
        return TypedResults.Ok(
            new NotificationList(
                unread,
                [
                    .. items.Select(n => new NotificationItem(
                        n.Id,
                        n.Kind,
                        n.Title,
                        n.Body,
                        n.Link,
                        n.ActorId is { } actor ? people.GetValueOrDefault(actor) : null,
                        n.CreatedAt,
                        n.ReadAt is not null
                    )),
                ]
            )
        );
    }

    private static async Task<Ok<UnreadCount>> Unread(CurrentUser me, WikiDbContext db, CancellationToken ct) =>
        TypedResults.Ok(new UnreadCount(await db.Notifications.CountAsync(n => n.RecipientId == me.UserId && n.ReadAt == null, ct)));

    private static async Task<Results<NoContent, ProblemResult>> MarkRead(
        Guid notificationId,
        CurrentUser me,
        WikiDbContext db,
        TimeProvider clock,
        CancellationToken ct
    )
    {
        var now = clock.GetUtcNow();
        // someone else's notification answers like a missing one
        var mine = db.Notifications.Where(n => n.Id == notificationId && n.RecipientId == me.UserId);
        if (!await mine.AnyAsync(ct))
            return NotFound();
        await mine.Where(n => n.ReadAt == null).ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> MarkAllRead(CurrentUser me, WikiDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db
            .Notifications.Where(n => n.RecipientId == me.UserId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemResult>> Delete(
        Guid notificationId,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    ) =>
        await db.Notifications.Where(n => n.Id == notificationId && n.RecipientId == me.UserId).ExecuteDeleteAsync(ct) == 0
            ? NotFound()
            : TypedResults.NoContent();

    private static async Task<NoContent> DeleteAll(CurrentUser me, WikiDbContext db, CancellationToken ct)
    {
        await db.Notifications.Where(n => n.RecipientId == me.UserId).ExecuteDeleteAsync(ct);
        return TypedResults.NoContent();
    }

    private static ProblemResult NotFound() =>
        ProblemResult.From(Fail.NotFound(new Problem("notification.not_found", null, "There is no such notification.")));
}
