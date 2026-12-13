using Microsoft.EntityFrameworkCore;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>An account as the admin's list and card show it.</summary>
public sealed record UserItem(
    Guid Id,
    string Login,
    string FullName,
    string Email,
    GlobalRole Role,
    UserStatus Status,
    AuthSource AuthSource,
    bool MustChangePassword,
    int FailedAttempts,
    DateTimeOffset? LockedAt,
    DateTimeOffset? LastSignInAt,
    DateTimeOffset CreatedAt,
    bool NewFromProvider
);

internal static class UserQueries
{
    public static IQueryable<UserItem> Items(this IQueryable<User> users) =>
        users.Select(u => new UserItem(
            u.Id,
            u.Login,
            u.FullName,
            u.Email,
            u.Role,
            u.Status,
            u.AuthSource,
            u.MustChangePassword,
            u.FailedAttempts,
            u.LockedAt,
            u.LastSignInAt,
            u.CreatedAt,
            u.AuthSource == AuthSource.Oidc && u.RolesReviewedAt == null
        ));

    public static Task<UserItem?> UserItemAsync(this WikiDbContext db, Guid userId, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.Id == userId).Items().SingleOrDefaultAsync(ct);

    /// <summary>The admin doing the action and the account it is done to, both tracked.</summary>
    public static async Task<Result<(User Actor, User Target)>> ActorAndTargetAsync(
        this WikiDbContext db,
        Guid actorId,
        Guid targetId,
        CancellationToken ct
    )
    {
        var users = await db.Users.Where(u => u.Id == actorId || u.Id == targetId).ToListAsync(ct);
        var actor = users.SingleOrDefault(u => u.Id == actorId);
        var target = users.SingleOrDefault(u => u.Id == targetId);
        if (actor is null || target is null)
            return Fail.NotFound(new Problem("user.not_found", null, "There is no such account."));
        return (actor, target);
    }

    /// <summary>Ends every active session of the account: a disabled account or a reset password signs it out everywhere.</summary>
    public static async Task EndSessionsAsync(this WikiDbContext db, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var sessions = await db.Sessions.Where(s => s.UserId == userId && s.EndedAt == null).ToListAsync(ct);
        foreach (var session in sessions)
            session.End(now);
    }
}
