namespace SddWiki.Domain.Accounts;

/// <summary>
/// An account (aggregate root). Created by an admin with a temporary password, by the Migrator (the owner) or by
/// an OIDC sign-in. Never deleted: a disabled account keeps the history and the audit pointing at a person.
/// </summary>
public sealed class User
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan TemporaryPasswordValidity = TimeSpan.FromHours(72);

    private User() { } // EF Core

    public Guid Id { get; private set; }
    public string Login { get; private set; } = "";
    public string FullName { get; private set; } = "";
    public string Email { get; private set; } = "";
    public GlobalRole Role { get; private set; }
    public UserStatus Status { get; private set; }
    public AuthSource AuthSource { get; private set; }
    public string? PasswordHash { get; private set; }
    public DateTimeOffset? PasswordChangedAt { get; private set; }
    public bool MustChangePassword { get; private set; }
    public DateTimeOffset? TemporaryPasswordExpiresAt { get; private set; }
    public int FailedAttempts { get; private set; }
    public DateTimeOffset? LockedAt { get; private set; }
    public DateTimeOffset? LastSignInAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// A local account with a temporary password: status Invited until the person sets an own password.
    /// <paramref name="expires"/> false: a starting password chosen by whoever installs (OWNER_PASSWORD) - it does not
    /// run out after 72 hours, but must still be replaced at the first sign-in.
    /// </summary>
    public static Result<User> Invite(
        string? login,
        string? fullName,
        string? email,
        GlobalRole role,
        string temporaryPassword,
        IPasswordHasher hasher,
        DateTimeOffset now,
        bool expires = true
    )
    {
        var normalizedLogin = AccountRules.NormalizeLogin(login);
        var trimmedName = (fullName ?? "").Trim();
        var trimmedEmail = (email ?? "").Trim();
        Problem?[] checks =
        [
            AccountRules.CheckLogin(normalizedLogin),
            AccountRules.CheckFullName(trimmedName),
            AccountRules.CheckEmail(trimmedEmail),
        ];
        var problems = checks.OfType<Problem>().ToList();
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        var user = new User
        {
            Id = Guid.CreateVersion7(now),
            Login = normalizedLogin,
            FullName = trimmedName,
            Email = trimmedEmail,
            Role = role,
            Status = UserStatus.Invited,
            AuthSource = AuthSource.Local,
            CreatedAt = now,
        };
        user.SetTemporaryPassword(temporaryPassword, hasher, now);
        if (!expires)
            user.TemporaryPasswordExpiresAt = null;
        return user;
    }

    /// <summary>
    /// Checks a password typed on the sign-in form and records the attempt. A locked or disabled account says so only
    /// to someone who knows its password; anyone else gets the same "wrong login or password" as for an unknown login.
    /// </summary>
    public SignInCheck SignIn(string password, IPasswordHasher hasher, DateTimeOffset now)
    {
        var passwordMatches = hasher.Verify(password, AuthSource == AuthSource.Local ? PasswordHash : null);
        if (Status is UserStatus.Disabled or UserStatus.Locked)
        {
            if (!passwordMatches)
                return new WrongPassword();
            return Status == UserStatus.Disabled ? new AccountDisabled() : new AccountLocked();
        }
        if (!passwordMatches)
        {
            FailedAttempts++;
            if (FailedAttempts < MaxFailedAttempts)
                return new WrongPassword();
            Status = UserStatus.Locked;
            LockedAt = now;
            return new AccountLocked();
        }
        if (MustChangePassword && TemporaryPasswordExpiresAt <= now)
            return new TemporaryPasswordExpired();

        FailedAttempts = 0;
        LastSignInAt = now;
        return MustChangePassword ? new PasswordChangeRequired() : new SignedIn();
    }

    /// <summary>After signing in with a temporary password: the person's own password, then the account is Active.</summary>
    public Result<Done> SetFirstPassword(string? newPassword, IPasswordHasher hasher, DateTimeOffset now)
    {
        if (!MustChangePassword)
            return Fail.Conflict(new Problem("account.password_already_set", null, "Your password is already set - use Change password."));
        var password = newPassword ?? "";
        var problems = PasswordPolicy.Check(password, Login, "/newPassword").ToList();
        if (problems.Count == 0 && hasher.Verify(password, PasswordHash))
            problems.Add(new Problem("password.same_as_temporary", "/newPassword", "Choose a password other than the temporary one."));
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        SetOwnPassword(password, hasher, now);
        if (Status == UserStatus.Invited)
            Status = UserStatus.Active;
        return Done.Value;
    }

    /// <summary>A signed-in person changes the password; the current one must be typed again.</summary>
    public Result<Done> ChangePassword(string? currentPassword, string? newPassword, IPasswordHasher hasher, DateTimeOffset now)
    {
        if (MustChangePassword)
            return Fail.Conflict(new Problem("account.password_change_required", null, "Set your first password before changing it."));
        if (!hasher.Verify(currentPassword ?? "", PasswordHash))
            return Fail.Invalid(new Problem("password.current_wrong", "/currentPassword", "The current password is wrong."));
        var password = newPassword ?? "";
        var problems = PasswordPolicy.Check(password, Login, "/newPassword");
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        SetOwnPassword(password, hasher, now);
        return Done.Value;
    }

    /// <summary>
    /// A new temporary password (admin reset, or the Migrator recovering the owner): unlocks the account, the person
    /// must set an own password at the next sign-in.
    /// </summary>
    public void IssueTemporaryPassword(string temporaryPassword, IPasswordHasher hasher, DateTimeOffset now)
    {
        SetTemporaryPassword(temporaryPassword, hasher, now);
        if (Status == UserStatus.Locked)
            Status = PasswordChangedAt is null ? UserStatus.Invited : UserStatus.Active;
    }

    private void SetTemporaryPassword(string temporaryPassword, IPasswordHasher hasher, DateTimeOffset now)
    {
        PasswordHash = hasher.Hash(temporaryPassword);
        MustChangePassword = true;
        TemporaryPasswordExpiresAt = now + TemporaryPasswordValidity;
        FailedAttempts = 0;
        LockedAt = null;
    }

    private void SetOwnPassword(string password, IPasswordHasher hasher, DateTimeOffset now)
    {
        PasswordHash = hasher.Hash(password);
        PasswordChangedAt = now;
        MustChangePassword = false;
        TemporaryPasswordExpiresAt = null;
    }
}
