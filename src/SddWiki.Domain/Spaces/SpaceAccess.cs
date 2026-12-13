using SddWiki.Domain.Accounts;

namespace SddWiki.Domain.Spaces;

/// <summary>
/// The only answer to "what may this person do in this space" (Content, Specs and Backups ask here). Not stored:
/// computed from the instance role, the membership and the visibility.
/// <code>
/// Admin or Owner of the instance        → Admin (every space, member or not)
/// member                                → their role
/// Everyone space, not a member          → Reader
/// Members space, not a member           → none (the space does not exist for them: 404)
/// archived space                        → at most Reader, except instance Admin/Owner
/// disabled or locked account            → none
/// </code>
/// </summary>
public static class SpaceAccess
{
    public static SpaceRole? RoleOf(Space space, User user)
    {
        if (user.Status is UserStatus.Disabled or UserStatus.Locked)
            return null;
        if (user.Role is GlobalRole.Owner or GlobalRole.Admin)
            return SpaceRole.Admin;

        var role = space.Members.SingleOrDefault(m => m.UserId == user.Id)?.Role
            ?? (space.Visibility == SpaceVisibility.Everyone ? SpaceRole.Reader : null);
        return space.IsArchived && role is not null ? SpaceRole.Reader : role;
    }

    /// <summary>
    /// The space as the person may see it: NotFound when they may not see it at all (a Members space stays a secret),
    /// Forbidden when they see it but their role is below <paramref name="needed"/>.
    /// </summary>
    public static Result<SpaceRole> Require(Space space, User user, SpaceRole needed)
    {
        if (RoleOf(space, user) is not { } role)
            return NotFound(space.Key);
        if (role < needed)
            return Fail.Forbidden(
                new Problem(
                    space.IsArchived ? "space.archived" : "space.role_required",
                    null,
                    space.IsArchived ? "The space is archived and read-only." : $"You need the {needed} role in this space."
                )
            );
        return role;
    }

    /// <summary>
    /// Archiving and restoring: the space's own Admins too, although an archived space caps everybody else at Reader.
    /// </summary>
    public static Result<Done> RequireArchiveManager(Space space, User user)
    {
        if (RoleOf(space, user) is null)
            return NotFound(space.Key);
        var memberRole = space.Members.SingleOrDefault(m => m.UserId == user.Id)?.Role;
        return user.Role is GlobalRole.Owner or GlobalRole.Admin || memberRole == SpaceRole.Admin
            ? Done.Value
            : Fail.Forbidden(new Problem("space.role_required", null, "You need the Admin role in this space."));
    }

    public static Failure NotFound(string key) =>
        Fail.NotFound(new Problem("space.not_found", null, $"There is no space {key.ToLowerInvariant()}."));
}
