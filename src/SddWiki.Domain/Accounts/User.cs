namespace SddWiki.Domain.Accounts;

/// <summary>
/// An account (aggregate root). Created by an admin with a temporary password, by the Migrator (the owner) or by
/// an OIDC sign-in. Never deleted: a disabled account keeps the history and the audit pointing at a person.
/// </summary>
public sealed class User
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan TemporaryPasswordValidity = TimeSpan.FromHours(72);

    private readonly List<ExternalIdentity> _externalIdentities = [];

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

    /// <summary>When an admin last set this account's role; empty for an account created by an OIDC sign-in = "new, look at it".</summary>
    public DateTimeOffset? RolesReviewedAt { get; private set; }

    public IReadOnlyCollection<ExternalIdentity> ExternalIdentities => _externalIdentities;

    /// <summary>
    /// Created by the first OIDC sign-in: Member (reads what is open to every signed-in person, no space memberships),
    /// active, no password. An admin gives more later.
    /// </summary>
    public static Result<User> Provision(string login, ExternalLogin external, DateTimeOffset now)
    {
        var email = (external.Email ?? "").Trim();
        var fullName = (external.FullName ?? "").Trim();
        if (fullName.Length == 0)
            fullName = email;
        if (fullName.Length > AccountRules.FullNameMaxLength)
            fullName = fullName[..AccountRules.FullNameMaxLength];
        Problem?[] checks = [AccountRules.CheckLogin(login), AccountRules.CheckEmail(email)];
        var problems = checks.OfType<Problem>().ToList();
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        var user = new User
        {
            Id = Guid.CreateVersion7(now),
            Login = login,
            FullName = fullName,
            Email = email,
            Role = GlobalRole.Member,
            Status = UserStatus.Active,
            AuthSource = AuthSource.Oidc,
            LastSignInAt = now,
            CreatedAt = now,
        };
        user._externalIdentities.Add(ExternalIdentity.Create(user.Id, external, now));
        return user;
    }

    /// <summary>Sign-in through a provider identity already pinned to this account.</summary>
    public SignInCheck SignInExternally(ExternalLogin external, DateTimeOffset now)
    {
        if (Status == UserStatus.Disabled)
            return new AccountDisabled();
        if (Status == UserStatus.Locked)
            return new AccountLocked();
        var identity = _externalIdentities.Single(i => i.Issuer == external.Issuer && i.Subject == external.Subject);
        identity.Used(external.Email, now);
        LastSignInAt = now;
        return MustChangePassword ? new PasswordChangeRequired() : new SignedIn();
    }

    /// <summary>Pins a provider identity (after an admin linked it); one identity per issuer.</summary>
    internal void LinkIdentity(ExternalLogin external, DateTimeOffset now)
    {
        if (_externalIdentities.Any(i => i.Issuer == external.Issuer))
            throw new InvalidOperationException($"Account {Login} already has an identity from {external.Issuer}.");
        _externalIdentities.Add(ExternalIdentity.Create(Id, external, now));
    }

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
    public Result<Done> SetFirstPassword(string? newPassword, PasswordPolicy policy, IPasswordHasher hasher, DateTimeOffset now)
    {
        if (!MustChangePassword)
            return Fail.Conflict(new Problem("account.password_already_set", null, "Your password is already set - use Change password."));
        var password = newPassword ?? "";
        var problems = policy.Check(password, Login, "/newPassword").ToList();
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
    public Result<Done> ChangePassword(
        string? currentPassword,
        string? newPassword,
        PasswordPolicy policy,
        IPasswordHasher hasher,
        DateTimeOffset now
    )
    {
        if (MustChangePassword)
            return Fail.Conflict(new Problem("account.password_change_required", null, "Set your first password before changing it."));
        if (!hasher.Verify(currentPassword ?? "", PasswordHash))
            return Fail.Invalid(new Problem("password.current_wrong", "/currentPassword", "The current password is wrong."));
        var password = newPassword ?? "";
        var problems = policy.Check(password, Login, "/newPassword");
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

    /// <summary>Name and e-mail, changed by an admin (and later by the person, for the e-mail).</summary>
    public Result<Done> UpdateDetails(string? fullName, string? email)
    {
        var trimmedName = (fullName ?? "").Trim();
        var trimmedEmail = (email ?? "").Trim();
        Problem?[] checks = [AccountRules.CheckFullName(trimmedName), AccountRules.CheckEmail(trimmedEmail)];
        var problems = checks.OfType<Problem>().ToList();
        if (problems.Count > 0)
            return Fail.Invalid(problems);
        FullName = trimmedName;
        Email = trimmedEmail;
        return Done.Value;
    }

    /// <summary>Back from Locked after too many wrong passwords; the counter starts again.</summary>
    public Result<Done> Unlock()
    {
        if (Status != UserStatus.Locked)
            return Fail.Conflict(new Problem("user.not_locked", null, "The account is not locked."));
        FailedAttempts = 0;
        LockedAt = null;
        Status = PasswordChangedAt is null && AuthSource == AuthSource.Local ? UserStatus.Invited : UserStatus.Active;
        return Done.Value;
    }

    /// <summary>A new temporary password from an admin; not for accounts that sign in through OIDC.</summary>
    public Result<Done> ResetPassword(string temporaryPassword, IPasswordHasher hasher, DateTimeOffset now)
    {
        if (AuthSource != AuthSource.Local)
            return Fail.Conflict(new Problem("user.no_password", null, "This account signs in with Microsoft and has no password."));
        if (Status == UserStatus.Disabled)
            return Fail.Conflict(new Problem("user.disabled", null, "Enable the account first."));
        IssueTemporaryPassword(temporaryPassword, hasher, now);
        return Done.Value;
    }

    /// <summary>The account can no longer sign in; its sessions end (the caller ends them), history stays.</summary>
    public Result<Done> Disable()
    {
        if (Status == UserStatus.Disabled)
            return Fail.Conflict(new Problem("user.already_disabled", null, "The account is already disabled."));
        Status = UserStatus.Disabled;
        return Done.Value;
    }

    public Result<Done> Enable()
    {
        if (Status != UserStatus.Disabled)
            return Fail.Conflict(new Problem("user.not_disabled", null, "The account is not disabled."));
        FailedAttempts = 0;
        LockedAt = null;
        Status = MustChangePassword ? UserStatus.Invited : UserStatus.Active;
        return Done.Value;
    }

    /// <summary>Role change; the rules of who may do it are in <see cref="UserAdministration"/>.</summary>
    internal Result<Done> SetRole(GlobalRole role, DateTimeOffset now)
    {
        Role = role;
        RolesReviewedAt = now;
        return Done.Value;
    }

    /// <summary>
    /// The starting password stays the person's own: no change at the first sign-in, the account is active at once.
    /// For a development installation whose owner password is known (Owner:MustChangePassword=false).
    /// </summary>
    public void KeepStartingPassword(DateTimeOffset now)
    {
        PasswordChangedAt = now;
        MustChangePassword = false;
        TemporaryPasswordExpiresAt = null;
        if (Status == UserStatus.Invited)
            Status = UserStatus.Active;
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
