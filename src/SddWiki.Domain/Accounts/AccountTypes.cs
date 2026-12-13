namespace SddWiki.Domain.Accounts;

/// <summary>Role in the whole instance. Owner and Admin manage users, backups and every space.</summary>
public enum GlobalRole
{
    Owner,
    Admin,
    Member,
}

/// <summary>Invited: has a temporary password and must set an own one. Locked: too many wrong passwords.</summary>
public enum UserStatus
{
    Invited,
    Active,
    Locked,
    Disabled,
}

/// <summary>How the account signs in: login and password, or an external OIDC provider (no password).</summary>
public enum AuthSource
{
    Local,
    Oidc,
}

/// <summary>How a session was started.</summary>
public enum SignInMethod
{
    Password,
    Oidc,
}
