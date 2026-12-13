namespace SddWiki.Domain.Accounts;

/// <summary>
/// What an admin or the owner may do to someone else's account. Shared rules: only Owner and Admin manage accounts,
/// nobody manages their own account here (that is "My account"), and the owner's account is out of reach for admins.
/// </summary>
public static class UserAdministration
{
    private static readonly Problem NotAdmin = new("user.admin_required", null, "Only an admin or the owner manages accounts.");
    private static readonly Problem Self = new("user.self", null, "Change your own account in My account.");
    private static readonly Problem OwnerProtected = new(
        "user.owner_protected",
        null,
        "The owner's account cannot be changed by an admin."
    );

    private static bool CanManageAccounts(GlobalRole role) => role is GlobalRole.Owner or GlobalRole.Admin;

    /// <summary>The checks every admin action starts with.</summary>
    public static Result<Done> CheckManages(User actor, User target)
    {
        if (!CanManageAccounts(actor.Role))
            return Fail.Forbidden(NotAdmin);
        if (actor.Id == target.Id)
            return Fail.Conflict(Self);
        if (target.Role == GlobalRole.Owner)
            return Fail.Forbidden(OwnerProtected);
        return Done.Value;
    }

    /// <summary>Owner and Admin can be given out by an admin; Owner only by transferring it.</summary>
    public static Result<Done> ChangeRole(User actor, User target, GlobalRole role, DateTimeOffset now)
    {
        if (role == GlobalRole.Owner)
            return Fail.Invalid(new Problem("user.role_owner", "/role", "The owner role is handed over with Transfer ownership."));
        return CheckManages(actor, target).Then(_ => target.SetRole(role, now));
    }

    /// <summary>
    /// The owner hands the role over: the target becomes Owner, the old owner Admin - one operation, so the instance
    /// never has zero or two owners. The new owner must be an active local account (the owner is the way in when OIDC fails).
    /// </summary>
    public static Result<Done> TransferOwnership(User owner, User target, DateTimeOffset now)
    {
        if (owner.Role != GlobalRole.Owner)
            return Fail.Forbidden(new Problem("user.owner_required", null, "Only the owner can hand the role over."));
        if (owner.Id == target.Id)
            return Fail.Conflict(Self);
        if (target.Status != UserStatus.Active || target.AuthSource != AuthSource.Local)
            return Fail.Conflict(
                new Problem("user.owner_candidate", null, "The new owner must be an active account that signs in with a password.")
            );

        owner.SetRole(GlobalRole.Admin, now);
        target.SetRole(GlobalRole.Owner, now);
        return Done.Value;
    }
}
