namespace SddWiki.Domain.Spaces;

/// <summary>
/// Role in one space. Reader reads, searches and downloads. Editor also creates, edits, moves, uploads and restores
/// versions. Admin also deletes pages, manages members, visibility and the archive, and moves specs between phases.
/// Ordered: a higher value can do everything a lower one can.
/// </summary>
public enum SpaceRole
{
    Reader = 1,
    Editor = 2,
    Admin = 3,
}

/// <summary>Everyone: every signed-in person reads it. Members: only its members see it at all.</summary>
public enum SpaceVisibility
{
    Everyone,
    Members,
}
