using System.ComponentModel;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Notifications;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

/// <summary>One comment as the reader sees it, with what they may do with it.</summary>
public sealed record CommentItem(
    Guid Id,
    PersonRef Author,
    [property: Description("Markdown; empty when deleted.")] string Body,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    bool Deleted,
    bool CanEdit,
    bool CanDelete
);

/// <summary>A thread: its first comment, the replies (oldest first) and whether it is resolved.</summary>
public sealed record CommentThread(
    CommentItem Comment,
    IReadOnlyList<CommentItem> Replies,
    DateTimeOffset? ResolvedAt,
    PersonRef? ResolvedBy,
    bool CanResolve,
    bool CanReply
);

internal static class CommentViews
{
    public static Failure NotFound() => Fail.NotFound(new Problem("comment.not_found", null, "There is no such comment."));

    /// <summary>Writing needs a space that is not archived; reading a page is enough otherwise.</summary>
    public static Result<Done> CanWrite(PageAccess access) =>
        access.Space.IsArchived ? Fail.Forbidden(new Problem("space.archived", null, "The space is archived and read-only.")) : Done.Value;

    public static string LinkTo(PageAccess access, Guid commentId) =>
        $"{Notify.SpaceLink(access.Space.Key)}/{string.Join('/', access.Page.Path.Split('/').Select(Uri.EscapeDataString))}#comment-{commentId}";

    extension(WikiDbContext db)
    {
        /// <summary>The comment and its page as the person may see it (404 when either is hidden from them).</summary>
        public async Task<Result<(PageComment Comment, PageAccess Access)>> CommentForAsync(
            Guid commentId,
            Guid userId,
            CancellationToken ct
        )
        {
            var comment = await db.PageComments.SingleOrDefaultAsync(c => c.Id == commentId, ct);
            if (comment is null)
                return NotFound();
            var access = await db.PageForAsync(comment.PageId, userId, SpaceRole.Reader, ct);
            return access.TryGet(out var found, out _) ? (comment, found) : NotFound();
        }

        /// <summary>The page's threads, newest first; resolved ones only when <paramref name="withResolved"/>.</summary>
        public async Task<List<CommentThread>> ThreadsAsync(PageAccess access, bool withResolved, CancellationToken ct)
        {
            var comments = await db
                .PageComments.AsNoTracking()
                .Where(c => c.PageId == access.Page.Id)
                .OrderBy(c => c.CreatedAt)
                .ToListAsync(ct);
            var ids = comments.Select(c => c.AuthorId).Concat(comments.Select(c => c.ResolvedById).OfType<Guid>()).Distinct().ToList();
            var people = await db
                .Users.AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => new PersonRef(u.Id, u.Login, u.FullName), ct);
            var me = access.Me.Id;
            var writable = !access.Space.IsArchived;
            var admin = access.Role == SpaceRole.Admin;
            CommentItem Item(PageComment c) =>
                new(
                    c.Id,
                    people[c.AuthorId],
                    c.Body,
                    c.CreatedAt,
                    c.EditedAt,
                    c.IsDeleted,
                    writable && !c.IsDeleted && c.AuthorId == me,
                    writable && !c.IsDeleted && (c.AuthorId == me || admin)
                );
            var replies = comments.Where(c => !c.IsThread).ToLookup(c => c.ThreadId);
            return comments
                .Where(c => c.IsThread && (withResolved || !c.IsResolved))
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new CommentThread(
                    Item(c),
                    replies[c.Id].Select(Item).ToList(),
                    c.ResolvedAt,
                    c.ResolvedById is { } by ? people[by] : null,
                    writable && (c.AuthorId == me || access.Role >= SpaceRole.Editor),
                    writable
                ))
                .ToList();
        }
    }
}

/// <summary>GET /api/pages/{pageId}/comments - the threads of a page, newest first, resolved ones included.</summary>
public static class GetPageComments
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Pages.Comments, Endpoint).WithName("Get page comments").WithSummary("Comment threads of a page");

    private static async Task<Results<Ok<List<CommentThread>>, ProblemResult>> Endpoint(
        Guid pageId,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var access = await db.PageForAsync(pageId, me.UserId, SpaceRole.Reader, ct);
        if (!access.TryGet(out var found, out var failure))
            return ProblemResult.From(failure);
        return TypedResults.Ok(await db.ThreadsAsync(found, withResolved: true, ct));
    }
}

/// <summary>POST /api/pages/{pageId}/comments - a new thread, or a reply when replyTo is given. Anyone who can read the page.</summary>
public static class AddPageComment
{
    public sealed record Request(
        [property: Description("Markdown; @login mentions a person.")] string? Body,
        [property: Description("A comment of the thread to answer; omitted: a new thread.")] Guid? ReplyTo
    );

    public sealed record Command(Guid ActorId, Guid PageId, Request Comment) : ICommand<Result<Guid>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Pages.Comments, Endpoint).WithName("Add page comment").WithSummary("Comment on a page or reply");

    private static async Task<Results<Created<Guid>, ProblemResult>> Endpoint(
        Guid pageId,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    )
    {
        var added = await sender.Send(new Command(me.UserId, pageId, request), ct);
        return added.TryGet(out var id, out var failure)
            ? TypedResults.Created(ApiEndpoints.Comments.Of(id), id)
            : ProblemResult.From(failure);
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Guid>>
    {
        public async ValueTask<Result<Guid>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.PageForAsync(command.PageId, command.ActorId, SpaceRole.Reader, cancellationToken);
            if (!found.TryGet(out var access, out var failure) || !CommentViews.CanWrite(access).TryGet(out _, out failure))
                return failure;
            PageComment? replyTo = null;
            if (command.Comment.ReplyTo is { } replyId)
            {
                replyTo = await db.PageComments.SingleOrDefaultAsync(c => c.Id == replyId && c.PageId == access.Page.Id, cancellationToken);
                if (replyTo is null)
                    return Fail.NotFound(new Problem("comment.not_found", "/replyTo", "There is no such comment on this page."));
            }
            var now = clock.GetUtcNow();
            if (
                !PageComment.Write(access.Page.Id, replyTo, command.ActorId, command.Comment.Body, now).TryGet(out var comment, out failure)
            )
                return failure;
            db.PageComments.Add(comment);

            var link = CommentViews.LinkTo(access, comment.Id);
            var title = access.Page.Title;
            var mentioned = await CommentNotices.MentionedAsync(db, access.Space, comment.Body, [], cancellationToken);
            await db.NotifyAsync(
                mentioned,
                command.ActorId,
                NotificationKind.PageComment,
                actor => ($"{actor} mentioned you on {title}", Excerpt(comment.Body)),
                link,
                now,
                cancellationToken
            );

            // a new thread goes to the people who wrote the page, a reply to the people in the thread
            List<Guid> others;
            if (comment.ThreadId is { } threadId)
                others = await db
                    .PageComments.Where(c => c.Id == threadId || c.ThreadId == threadId)
                    .Select(c => c.AuthorId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
            else
                others = await db
                    .PageVersions.Where(v => v.PageId == access.Page.Id)
                    .Select(v => v.AuthorId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
            var readers = await CommentNotices.WhoCanReadAsync(db, access.Space, others.Except(mentioned), cancellationToken);
            await db.NotifyAsync(
                readers,
                command.ActorId,
                NotificationKind.PageComment,
                actor =>
                    (comment.ThreadId is null ? $"{actor} commented on {title}" : $"{actor} replied on {title}", Excerpt(comment.Body)),
                link,
                now,
                cancellationToken
            );
            return comment.Id;
        }
    }

    internal static string Excerpt(string body) => body.Length <= 280 ? body : body[..279] + "…";
}

/// <summary>PUT /api/comments/{commentId} - the author changes the text; people newly mentioned are told.</summary>
public static class EditPageComment
{
    public sealed record Request(string? Body);

    public sealed record Command(Guid ActorId, Guid CommentId, Request Comment) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Comments.ById, Endpoint).WithName("Edit page comment").WithSummary("Change your comment");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid commentId,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, commentId, request), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.CommentForAsync(command.CommentId, command.ActorId, cancellationToken);
            if (!found.TryGet(out var pair, out var failure) || !CommentViews.CanWrite(pair.Access).TryGet(out _, out failure))
                return failure;
            var (comment, access) = pair;
            var before = PageComment.Mentions(comment.Body);
            var now = clock.GetUtcNow();
            if (!comment.Edit(command.ActorId, command.Comment.Body, now).TryGet(out _, out failure))
                return failure;
            var mentioned = await CommentNotices.MentionedAsync(db, access.Space, comment.Body, before, cancellationToken);
            var title = access.Page.Title;
            await db.NotifyAsync(
                mentioned,
                command.ActorId,
                NotificationKind.PageComment,
                actor => ($"{actor} mentioned you on {title}", AddPageComment.Excerpt(comment.Body)),
                CommentViews.LinkTo(access, comment.Id),
                now,
                cancellationToken
            );
            return Done.Value;
        }
    }
}

/// <summary>DELETE /api/comments/{commentId} - the author or a space admin; a thread with replies stays as "deleted".</summary>
public static class DeletePageComment
{
    public sealed record Command(Guid ActorId, Guid CommentId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapDelete(ApiEndpoints.Comments.ById, Endpoint).WithName("Delete page comment").WithSummary("Delete a comment");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid commentId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, commentId), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.CommentForAsync(command.CommentId, command.ActorId, cancellationToken);
            if (!found.TryGet(out var pair, out var failure) || !CommentViews.CanWrite(pair.Access).TryGet(out _, out failure))
                return failure;
            var (comment, access) = pair;
            var hasReplies = comment.IsThread && await db.PageComments.AnyAsync(c => c.ThreadId == comment.Id, cancellationToken);
            if (
                !comment
                    .Delete(command.ActorId, access.Role == SpaceRole.Admin, hasReplies, clock.GetUtcNow())
                    .TryGet(out var remove, out failure)
            )
                return failure;
            if (remove)
                db.PageComments.Remove(comment);
            // the last reply gone under a deleted thread: nothing is left to show
            if (remove && comment.ThreadId is { } threadId)
            {
                var thread = await db.PageComments.SingleAsync(c => c.Id == threadId, cancellationToken);
                if (
                    thread.IsDeleted
                    && !await db.PageComments.AnyAsync(c => c.ThreadId == threadId && c.Id != comment.Id, cancellationToken)
                )
                    db.PageComments.Remove(thread);
            }
            return Done.Value;
        }
    }
}

/// <summary>POST /api/comments/{commentId}/resolve - resolve or reopen a thread (its author or an editor).</summary>
public static class ResolvePageComment
{
    public sealed record Request(bool Resolved);

    public sealed record Command(Guid ActorId, Guid CommentId, bool Resolved) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Comments.Resolve, Endpoint).WithName("Resolve page comment").WithSummary("Resolve or reopen a thread");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Guid commentId,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, commentId, request.Resolved), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.CommentForAsync(command.CommentId, command.ActorId, cancellationToken);
            if (!found.TryGet(out var pair, out var failure) || !CommentViews.CanWrite(pair.Access).TryGet(out _, out failure))
                return failure;
            var (comment, access) = pair;
            return comment.SetResolved(command.Resolved, command.ActorId, access.Role >= SpaceRole.Editor, clock.GetUtcNow());
        }
    }
}

/// <summary>Who hears about a comment: only active people who can read the space.</summary>
internal static class CommentNotices
{
    /// <summary>Accounts mentioned in <paramref name="body"/> (and not already in <paramref name="before"/>) that can read the space.</summary>
    public static async Task<List<Guid>> MentionedAsync(
        WikiDbContext db,
        Space space,
        string body,
        IReadOnlyCollection<string> before,
        CancellationToken ct
    )
    {
        var logins = PageComment.Mentions(body).Except(before).ToList();
        if (logins.Count == 0)
            return [];
        var users = await db.Users.AsNoTracking().Where(u => logins.Contains(u.Login)).ToListAsync(ct);
        return users.Where(u => SpaceAccess.RoleOf(space, u) is not null).Select(u => u.Id).ToList();
    }

    public static async Task<List<Guid>> WhoCanReadAsync(WikiDbContext db, Space space, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var wanted = ids.ToList();
        var users = await db.Users.AsNoTracking().Where(u => wanted.Contains(u.Id)).ToListAsync(ct);
        return users.Where(u => SpaceAccess.RoleOf(space, u) is not null).Select(u => u.Id).ToList();
    }
}
