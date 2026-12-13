namespace SddWiki.Domain.Spaces;

/// <summary>A person in a space with a role (part of the <see cref="Space"/> aggregate).</summary>
public sealed class SpaceMember
{
    private SpaceMember() { } // EF Core

    public Guid SpaceId { get; private init; }
    public Guid UserId { get; private init; }
    public SpaceRole Role { get; private set; }
    public DateTimeOffset AddedAt { get; private init; }
    public Guid AddedById { get; private init; }

    internal static SpaceMember Create(Guid spaceId, Guid userId, SpaceRole role, Guid addedById, DateTimeOffset now) =>
        new()
        {
            SpaceId = spaceId,
            UserId = userId,
            Role = role,
            AddedAt = now,
            AddedById = addedById,
        };

    internal void ChangeRole(SpaceRole role) => Role = role;
}
