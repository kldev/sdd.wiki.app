namespace SddWiki.Domain.Notifications;

/// <summary>What a notification is about; the front picks its icon by it.</summary>
public enum NotificationKind
{
    /// <summary>Someone asks you to approve a phase of a spec.</summary>
    ApprovalRequested,

    /// <summary>The person you asked approved or rejected.</summary>
    ApprovalDecided,

    /// <summary>An approved requirement of a spec you own or work on was changed.</summary>
    RequirementChanged,

    /// <summary>You were added to a space, your role there changed or you were removed.</summary>
    SpaceAccess,

    /// <summary>A comment on a page you wrote, in a thread you are in, or one that mentions you.</summary>
    PageComment,
}

/// <summary>
/// A message for one person in the app (the bell in the toolbar), written in the same transaction as what it tells
/// about. Nobody is told about their own action.
/// </summary>
public sealed class Notification
{
    public const int TitleMaxLength = 200;
    public const int BodyMaxLength = 1000;
    public const int LinkMaxLength = 500;

    private Notification() { }

    public Guid Id { get; private init; }
    public Guid RecipientId { get; private init; }
    public NotificationKind Kind { get; private init; }
    public string Title { get; private init; } = "";
    public string Body { get; private init; } = "";

    /// <summary>Where a click goes in the app, e.g. /specs?space=PRJ&amp;spec=SPEC-02.</summary>
    public string Link { get; private init; } = "";

    /// <summary>Who did it; null when the system did.</summary>
    public Guid? ActorId { get; private init; }
    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset? ReadAt { get; private set; }

    /// <summary>A notification for <paramref name="recipientId"/>, or none when it is the person who acted.</summary>
    public static Notification? For(
        Guid recipientId,
        Guid? actorId,
        NotificationKind kind,
        string title,
        string body,
        string link,
        DateTimeOffset now
    ) =>
        recipientId == actorId
            ? null
            : new Notification
            {
                Id = Guid.CreateVersion7(now),
                RecipientId = recipientId,
                ActorId = actorId,
                Kind = kind,
                Title = Cut(title, TitleMaxLength),
                Body = Cut(body, BodyMaxLength),
                Link = Cut(link, LinkMaxLength),
                CreatedAt = now,
            };

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
}
