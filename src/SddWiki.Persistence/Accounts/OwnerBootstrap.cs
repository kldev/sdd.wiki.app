using Microsoft.EntityFrameworkCore;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;

namespace SddWiki.Persistence.Accounts;

/// <summary>Owner account from configuration (section Owner, env Owner__Login, Owner__FullName, Owner__Email, Owner__Password).</summary>
public sealed class OwnerSettings
{
    public const string Section = "Owner";

    public string? Login { get; init; }
    public string? FullName { get; init; }
    public string? Email { get; init; }

    /// <summary>Optional starting password; without it a temporary one is generated and printed once.</summary>
    public string? Password { get; init; }

    /// <summary>
    /// False: the starting <see cref="Password"/> is kept, no change at the first sign-in (development). Ignored without a
    /// starting password - a generated one is always temporary.
    /// </summary>
    public bool MustChangePassword { get; init; } = true;
}

/// <summary>
/// What the Migrator did with the owner. TemporaryPassword is the generated one, shown once and never stored in plain
/// text; null when the starting password came from the settings (the installer already knows it).
/// </summary>
public sealed record OwnerIssued(string Login, string? TemporaryPassword, bool MustChangePassword = true);

/// <summary>The first account of an installation, and the way back in when the owner's password is lost.</summary>
public static class OwnerBootstrap
{
    /// <summary>The owner is created only on an empty installation.</summary>
    public static Task<bool> HasAccountsAsync(WikiDbContext db, CancellationToken ct) => db.Users.AnyAsync(ct);

    /// <summary>The first account: owner with a temporary password. Call only when <see cref="HasAccountsAsync"/> is false.</summary>
    public static async Task<Result<OwnerIssued>> CreateAsync(
        WikiDbContext db,
        OwnerSettings settings,
        PasswordPolicy policy,
        IPasswordHasher hasher,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var given = string.IsNullOrEmpty(settings.Password) ? null : settings.Password;
        if (given is not null)
        {
            var problems = policy.Check(given, AccountRules.NormalizeLogin(settings.Login), "/Owner/Password");
            if (problems.Count > 0)
                return Fail.Invalid(problems);
        }

        var password = given ?? TemporaryPassword.Generate();
        var created = User.Invite(
            settings.Login,
            settings.FullName,
            settings.Email,
            GlobalRole.Owner,
            password,
            hasher,
            now,
            expires: given is null
        );
        if (!created.TryGet(out var owner, out var failure))
            return failure;
        if (given is not null && !settings.MustChangePassword)
            owner.KeepStartingPassword(now);
        db.Users.Add(owner);
        await db.SaveChangesAsync(ct);
        return new OwnerIssued(owner.Login, given is null ? password : null, owner.MustChangePassword);
    }

    /// <summary>New temporary password for the owner (also unlocks the account).</summary>
    public static async Task<Result<OwnerIssued>> ResetPasswordAsync(
        WikiDbContext db,
        IPasswordHasher hasher,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var owner = await db.Users.SingleOrDefaultAsync(u => u.Role == GlobalRole.Owner, ct);
        if (owner is null)
            return Fail.NotFound(new Problem("owner.not_found", null, "There is no owner yet - run the Migrator without options first."));

        var temporaryPassword = TemporaryPassword.Generate();
        owner.IssueTemporaryPassword(temporaryPassword, hasher, now);
        await db.SaveChangesAsync(ct);
        return new OwnerIssued(owner.Login, temporaryPassword);
    }
}
