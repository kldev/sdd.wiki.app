namespace SddWiki.Domain.Accounts;

/// <summary>Password correct, the person can work.</summary>
public sealed record SignedIn;

/// <summary>Temporary password correct: the person must set an own password before anything else.</summary>
public sealed record PasswordChangeRequired;

/// <summary>Wrong login or password (also for an unknown login - the answer does not tell which).</summary>
public sealed record WrongPassword;

/// <summary>Too many wrong passwords in a row; an admin must unlock the account.</summary>
public sealed record AccountLocked;

/// <summary>The temporary password is older than 72 hours; an admin must issue a new one.</summary>
public sealed record TemporaryPasswordExpired;

/// <summary>The account is disabled.</summary>
public sealed record AccountDisabled;

/// <summary>
/// What a sign-in attempt found. Not a <see cref="Failure"/>: a refused attempt still changes the account
/// (the wrong-password counter, the lock) and that change must be saved, not rolled back.
/// </summary>
public union SignInCheck(SignedIn, PasswordChangeRequired, WrongPassword, AccountLocked, TemporaryPasswordExpired, AccountDisabled);
