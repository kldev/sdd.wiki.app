using System.Text.RegularExpressions;

namespace SddWiki.Domain.Spaces;

/// <summary>
/// A top-level folder of pages with its own members and visibility (aggregate root). The key is the first segment of
/// every path in it (ord/specs/...) and never changes. A space always has at least one member with the Admin role.
/// </summary>
public sealed partial class Space
{
    public const int NameMaxLength = 80;
    public const int DescriptionMaxLength = 300;

    private readonly List<SpaceMember> _members = [];

    private Space() { } // EF Core

    public Guid Id { get; private init; }
    public string Key { get; private init; } = "";
    public string Name { get; private set; } = "";
    public string? Description { get; private set; }
    public SpaceVisibility Visibility { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private init; }
    public Guid CreatedById { get; private init; }

    public IReadOnlyCollection<SpaceMember> Members => _members;

    public bool IsArchived => ArchivedAt is not null;

    [GeneratedRegex("^[A-Z0-9]{2,6}$")]
    private static partial Regex KeyPattern();

    /// <summary>Keys are compared upper-case; in paths they are written lower-case.</summary>
    public static string NormalizeKey(string? key) => (key ?? "").Trim().ToUpperInvariant();

    /// <summary>A new space; the person creating it becomes its first Admin.</summary>
    public static Result<Space> Create(
        string? key,
        string? name,
        string? description,
        SpaceVisibility visibility,
        Guid creatorId,
        DateTimeOffset now
    )
    {
        var normalizedKey = NormalizeKey(key);
        var problems = new List<Problem>();
        if (!KeyPattern().IsMatch(normalizedKey))
            problems.Add(new Problem("space.key_invalid", "/key", "Key: 2-6 letters A-Z or digits, e.g. ORD."));
        problems.AddRange(CheckDetails(name, description));
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        var space = new Space
        {
            Id = Guid.CreateVersion7(now),
            Key = normalizedKey,
            Name = name!.Trim(),
            Description = Clean(description),
            Visibility = visibility,
            CreatedAt = now,
            CreatedById = creatorId,
        };
        space._members.Add(SpaceMember.Create(space.Id, creatorId, SpaceRole.Admin, creatorId, now));
        return space;
    }

    public Result<Done> Update(string? name, string? description, SpaceVisibility visibility)
    {
        var problems = CheckDetails(name, description);
        if (problems.Count > 0)
            return Fail.Invalid(problems);
        Name = name!.Trim();
        Description = Clean(description);
        Visibility = visibility;
        return Done.Value;
    }

    public Result<Done> Archive(DateTimeOffset now)
    {
        if (IsArchived)
            return Fail.Conflict(new Problem("space.already_archived", null, "The space is already archived."));
        ArchivedAt = now;
        return Done.Value;
    }

    public Result<Done> Restore()
    {
        if (!IsArchived)
            return Fail.Conflict(new Problem("space.not_archived", null, "The space is not archived."));
        if (_members.All(m => m.Role != SpaceRole.Admin))
            return Fail.Conflict(new Problem("space.no_admin", null, "Give the space an Admin before restoring it."));
        ArchivedAt = null;
        return Done.Value;
    }

    /// <summary>Adds the person or changes their role.</summary>
    public Result<Done> SetMember(Guid userId, SpaceRole role, Guid byId, DateTimeOffset now)
    {
        var member = _members.SingleOrDefault(m => m.UserId == userId);
        if (member is null)
        {
            _members.Add(SpaceMember.Create(Id, userId, role, byId, now));
            return Done.Value;
        }
        if (member.Role == SpaceRole.Admin && role != SpaceRole.Admin && IsLastAdmin(member))
            return LastAdmin();
        member.ChangeRole(role);
        return Done.Value;
    }

    public Result<Done> RemoveMember(Guid userId)
    {
        var member = _members.SingleOrDefault(m => m.UserId == userId);
        if (member is null)
            return Fail.NotFound(new Problem("space.member_not_found", null, "The person is not a member of this space."));
        if (member.Role == SpaceRole.Admin && IsLastAdmin(member))
            return LastAdmin();
        _members.Remove(member);
        return Done.Value;
    }

    // archived spaces are frozen; the rule applies to active ones
    private bool IsLastAdmin(SpaceMember member) =>
        !IsArchived && _members.Count(m => m.Role == SpaceRole.Admin) == 1 && member.Role == SpaceRole.Admin;

    private static Failure LastAdmin() =>
        Fail.Conflict(new Problem("space.last_admin", null, "A space needs at least one Admin: add another Admin first."));

    private static List<Problem> CheckDetails(string? name, string? description)
    {
        var problems = new List<Problem>();
        var trimmedName = (name ?? "").Trim();
        if (trimmedName.Length is 0 or > NameMaxLength)
            problems.Add(new Problem("space.name_invalid", "/name", $"Name: 1-{NameMaxLength} characters."));
        if (Clean(description) is { Length: > DescriptionMaxLength })
            problems.Add(
                new Problem("space.description_invalid", "/description", $"Description: at most {DescriptionMaxLength} characters.")
            );
        return problems;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
