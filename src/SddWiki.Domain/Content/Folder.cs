namespace SddWiki.Domain.Content;

/// <summary>
/// An empty folder made with "New folder". A folder with pages exists through their paths and needs no entry; the
/// entry goes away when the first page lands in it.
/// </summary>
public sealed class Folder
{
    private Folder() { } // EF Core

    public Guid Id { get; private init; }
    public Guid SpaceId { get; private init; }
    public string Path { get; private init; } = "";
    public string PathKey { get; private init; } = "";
    public DateTimeOffset CreatedAt { get; private init; }

    public static Result<Folder> Create(Guid spaceId, string? path, DateTimeOffset now) =>
        ContentPath
            .Folder(path)
            .Map(p => new Folder
            {
                Id = Guid.CreateVersion7(now),
                SpaceId = spaceId,
                Path = p,
                PathKey = ContentPath.Key(p),
                CreatedAt = now,
            });
}
