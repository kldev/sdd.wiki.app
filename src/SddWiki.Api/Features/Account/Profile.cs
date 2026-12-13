using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>The signed-in person as the front sees them (answer of sign-in and of GET /api/me).</summary>
public sealed record Profile(
    Guid Id,
    string Login,
    string FullName,
    string Email,
    GlobalRole Role,
    AuthSource AuthSource,
    bool MustChangePassword,
    DateTimeOffset? PasswordChangedAt
);

internal static class ProfileQueries
{
    public static Profile ToProfile(this User user) =>
        new(user.Id, user.Login, user.FullName, user.Email, user.Role, user.AuthSource, user.MustChangePassword, user.PasswordChangedAt);

    public static Task<Profile?> ProfileAsync(this WikiDbContext db, Guid userId, CancellationToken ct) =>
        db
            .Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new Profile(u.Id, u.Login, u.FullName, u.Email, u.Role, u.AuthSource, u.MustChangePassword, u.PasswordChangedAt))
            .SingleOrDefaultAsync(ct);
}
