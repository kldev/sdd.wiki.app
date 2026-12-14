using System.Text.RegularExpressions;

namespace SddWiki.Domain.Content;

/// <summary>
/// A comment on a page: a thread starts with a comment without a parent, replies hang on it (one level; a reply to a
/// reply joins the same thread). A thread can be resolved and reopened. Markdown text, mentions as @login.
/// </summary>
public sealed partial class PageComment
{
    public const int BodyMaxLength = 5000;

    private PageComment() { }

    public Guid Id { get; private init; }
    public Guid PageId { get; private init; }

    /// <summary>The thread's first comment; null for that first comment itself.</summary>
    public Guid? ThreadId { get; private init; }
    public Guid AuthorId { get; private init; }
    public string Body { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset? EditedAt { get; private set; }

    /// <summary>A thread's first comment with replies is kept as "deleted" so the replies keep their place.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public Guid? ResolvedById { get; private set; }

    public bool IsThread => ThreadId is null;
    public bool IsDeleted => DeletedAt is not null;
    public bool IsResolved => ResolvedAt is not null;

    /// <summary>A new thread, or a reply when <paramref name="replyTo"/> is given (any comment of the thread).</summary>
    public static Result<PageComment> Write(Guid pageId, PageComment? replyTo, Guid authorId, string? body, DateTimeOffset now)
    {
        if (!Check(body).TryGet(out var text, out var failure))
            return failure;
        if (replyTo is not null && replyTo.PageId != pageId)
            return Fail.NotFound(new Problem("comment.not_found", "/replyTo", "There is no such comment on this page."));
        return new PageComment
        {
            Id = Guid.CreateVersion7(now),
            PageId = pageId,
            ThreadId = replyTo is null ? null : replyTo.ThreadId ?? replyTo.Id,
            AuthorId = authorId,
            Body = text,
            CreatedAt = now,
        };
    }

    /// <summary>Only the author changes the text.</summary>
    public Result<Done> Edit(Guid actorId, string? body, DateTimeOffset now)
    {
        if (IsDeleted)
            return Gone();
        if (actorId != AuthorId)
            return Fail.Forbidden(new Problem("comment.not_author", null, "Only the author can change a comment."));
        if (!Check(body).TryGet(out var text, out var failure))
            return failure;
        if (text != Body)
            (Body, EditedAt) = (text, now);
        return Done.Value;
    }

    /// <summary>The author or a space admin. Returns true when the row goes away, false when it stays as "deleted".</summary>
    public Result<bool> Delete(Guid actorId, bool spaceAdmin, bool hasReplies, DateTimeOffset now)
    {
        if (IsDeleted)
            return Gone();
        if (actorId != AuthorId && !spaceAdmin)
            return Fail.Forbidden(new Problem("comment.not_author", null, "Only the author or a space admin can delete a comment."));
        if (IsThread && hasReplies)
        {
            (Body, DeletedAt) = ("", now);
            return false;
        }
        return true;
    }

    /// <summary>Resolving or reopening a thread: its author or anyone who may edit the page.</summary>
    public Result<Done> SetResolved(bool resolved, Guid actorId, bool canEditPage, DateTimeOffset now)
    {
        if (!IsThread)
            return Fail.Invalid(new Problem("comment.not_thread", null, "Only a thread can be resolved."));
        if (actorId != AuthorId && !canEditPage)
            return Fail.Forbidden(
                new Problem("comment.resolve_role", null, "The thread's author or an editor of the page can resolve it.")
            );
        if (!resolved)
            (ResolvedAt, ResolvedById) = (null, null);
        else if (ResolvedAt is null)
            (ResolvedAt, ResolvedById) = (now, actorId);
        return Done.Value;
    }

    /// <summary>Logins mentioned as @login (lower case, each once), not inside an e-mail address.</summary>
    public static IReadOnlyList<string> Mentions(string body) =>
        MentionPattern().Matches(body).Select(m => m.Groups[1].Value.ToLowerInvariant()).Distinct().ToList();

    private static Result<string> Check(string? body)
    {
        var text = (body ?? "").Trim();
        if (text.Length == 0)
            return Fail.Invalid(new Problem("comment.empty", "/body", "Write something."));
        if (text.Length > BodyMaxLength)
            return Fail.Invalid(new Problem("comment.too_long", "/body", $"At most {BodyMaxLength} characters."));
        return text;
    }

    private static Failure Gone() => Fail.NotFound(new Problem("comment.not_found", null, "The comment was deleted."));

    // the same characters as a login (AccountRules), not after a letter, digit, dot or @ (so no e-mail addresses)
    [GeneratedRegex(@"(?<![\w.@])@([a-z0-9](?:[a-z0-9.-]*[a-z0-9])?)", RegexOptions.IgnoreCase)]
    private static partial Regex MentionPattern();
}
