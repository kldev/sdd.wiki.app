using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Backups;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Backups;

/// <summary>What data.json holds: enough to bring a space back. Users without passwords, sessions or tokens.</summary>
public sealed record BackupData(int Schema, DateTimeOffset CreatedAt, List<BackupUser> Users, List<BackupSpace> Spaces);

public sealed record BackupUser(Guid Id, string Login, string FullName, string Email, GlobalRole Role, UserStatus Status);

public sealed record BackupSpace(
    Guid Id,
    string Key,
    string Name,
    string? Description,
    SpaceVisibility Visibility,
    DateTimeOffset? ArchivedAt,
    List<BackupMember> Members,
    List<string> Folders,
    List<BackupPage> Pages
);

public sealed record BackupMember(Guid UserId, string Login, SpaceRole Role);

public sealed record BackupPage(
    Guid Id,
    string Path,
    int CurrentVersion,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DeletedAt,
    List<BackupVersion> Versions
)
{
    public string Content => Versions.Single(v => v.Number == CurrentVersion).Content;
}

public sealed record BackupVersion(
    int Number,
    string Content,
    string Note,
    Guid AuthorId,
    DateTimeOffset CreatedAt,
    VersionOrigin Origin,
    int? RestoredFrom
);

/// <summary>One file of the archive with its SHA-256, listed in manifest.json.</summary>
public sealed record BackupFile(string Path, long Size, string Sha256);

/// <summary>
/// The archive: a .tar.gz with data.json (spaces, members, folders, every page version, users without secrets), the
/// current pages as Markdown under spaces/&lt;key&gt;/ and specs as their three Markdown files under
/// spaces/&lt;key&gt;/specs/ - readable without the app - and manifest.json last, with the SHA-256 of every file.
/// </summary>
public static class BackupArchive
{
    public const int Schema = 1;
    public const string DataFile = "data.json";
    public const string ManifestFile = "manifest.json";

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Writes the whole wiki to <paramref name="target"/> (a file stream) and says what went in.</summary>
    public static async Task<BackupContents> WriteAsync(WikiDbContext db, Stream target, DateTimeOffset now, CancellationToken ct)
    {
        var data = await ReadDataAsync(db, now, ct);
        var files = new List<BackupFile>();
        await using (var gzip = new GZipStream(target, CompressionLevel.Optimal, leaveOpen: true))
        await using (var tar = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: false))
        {
            await AddAsync(tar, files, DataFile, JsonSerializer.SerializeToUtf8Bytes(data, Json), now, ct);
            foreach (var space in data.Spaces)
            foreach (var page in space.Pages.Where(p => p.DeletedAt is null))
                await AddAsync(
                    tar,
                    files,
                    $"spaces/{space.Key.ToLowerInvariant()}/{page.Path}",
                    Encoding.UTF8.GetBytes(page.Content),
                    now,
                    ct
                );
            foreach (var (path, text) in await SpecFilesAsync(db, now, ct))
                await AddAsync(tar, files, path, Encoding.UTF8.GetBytes(text), now, ct);
            var manifest = new
            {
                schema = Schema,
                app = "sdd-wiki",
                createdAt = now,
                files,
            };
            await AddAsync(tar, null, ManifestFile, JsonSerializer.SerializeToUtf8Bytes(manifest, Json), now, ct);
        }
        return new BackupContents(
            target.Length,
            files.Count + 1,
            data.Spaces.Count,
            data.Spaces.Sum(s => s.Pages.Count(p => p.DeletedAt is null))
        );
    }

    /// <summary>Reads data.json back from an archive stream (S3 or a downloaded file).</summary>
    public static async Task<BackupData> ReadDataAsync(Stream archive, CancellationToken ct)
    {
        await using var gzip = new GZipStream(archive, CompressionMode.Decompress);
        await using var tar = new TarReader(gzip);
        while (await tar.GetNextEntryAsync(copyData: false, ct) is { } entry)
            if (entry.Name == DataFile && entry.DataStream is { } stream)
            {
                var data = await JsonSerializer.DeserializeAsync<BackupData>(stream, Json, ct);
                if (data is null || data.Schema != Schema)
                    throw new InvalidDataException($"data.json has schema {data?.Schema}, this version reads {Schema}.");
                return data;
            }
        throw new InvalidDataException("The archive has no data.json.");
    }

    private static async Task AddAsync(
        TarWriter tar,
        List<BackupFile>? files,
        string path,
        byte[] bytes,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var entry = new PaxTarEntry(TarEntryType.RegularFile, path) { DataStream = new MemoryStream(bytes), ModificationTime = now };
        await tar.WriteEntryAsync(entry, ct);
        files?.Add(new BackupFile(path, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes))));
    }

    private static async Task<BackupData> ReadDataAsync(WikiDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var users = await db
            .Users.AsNoTracking()
            .OrderBy(u => u.Login)
            .Select(u => new BackupUser(u.Id, u.Login, u.FullName, u.Email, u.Role, u.Status))
            .ToListAsync(ct);
        var logins = users.ToDictionary(u => u.Id, u => u.Login);
        var spaces = await db.Spaces.AsNoTracking().Include(s => s.Members).OrderBy(s => s.Key).ToListAsync(ct);
        var folders = await db.Folders.AsNoTracking().Select(f => new { f.SpaceId, f.Path }).ToListAsync(ct);
        var pages = await db.Pages.AsNoTracking().OrderBy(p => p.Path).ToListAsync(ct);
        var versions = (await db.PageVersions.AsNoTracking().OrderBy(v => v.Number).ToListAsync(ct)).ToLookup(v => v.PageId);
        return new BackupData(
            Schema,
            now,
            users,
            spaces
                .Select(s => new BackupSpace(
                    s.Id,
                    s.Key,
                    s.Name,
                    s.Description,
                    s.Visibility,
                    s.ArchivedAt,
                    s.Members.Select(m => new BackupMember(m.UserId, logins.GetValueOrDefault(m.UserId, ""), m.Role)).ToList(),
                    folders.Where(f => f.SpaceId == s.Id).Select(f => f.Path).Order().ToList(),
                    pages
                        .Where(p => p.SpaceId == s.Id)
                        .Select(p => new BackupPage(
                            p.Id,
                            p.Path,
                            p.CurrentVersion,
                            p.CreatedAt,
                            p.DeletedAt,
                            versions[p.Id]
                                .Select(v => new BackupVersion(
                                    v.Number,
                                    v.Content,
                                    v.Note,
                                    v.AuthorId,
                                    v.CreatedAt,
                                    v.Origin,
                                    v.RestoredFrom
                                ))
                                .ToList()
                        ))
                        .ToList()
                ))
                .ToList()
        );
    }

    private static async Task<List<(string Path, string Text)>> SpecFilesAsync(WikiDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var specs = await db
            .Specs.AsNoTracking()
            .Include(s => s.Requirements)
                .ThenInclude(r => r.Criteria)
            .Include(s => s.Tasks)
            .AsSplitQuery()
            .ToListAsync(ct);
        var keys = await db.Spaces.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Key, ct);
        var logins = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Login, ct);
        var files = new List<(string, string)>();
        foreach (var spec in specs.OrderBy(s => s.Number))
        {
            var key = keys[spec.SpaceId];
            var export = SpecMarkdown.Export(spec, key, id => logins.GetValueOrDefault(id), now);
            var folder = $"spaces/{key.ToLowerInvariant()}/specs/{spec.Key}";
            files.Add(($"{folder}/requirements.md", export.Requirements));
            files.Add(($"{folder}/design.md", export.Design));
            files.Add(($"{folder}/tasks.md", export.Tasks));
        }
        return files;
    }
}
