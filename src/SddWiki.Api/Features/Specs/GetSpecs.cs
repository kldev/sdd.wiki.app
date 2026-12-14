using System.ComponentModel;
using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>
/// GET /api/specs?space=&amp;phase=&amp;waitingForMe= - specs in the spaces the person may see, archived ones too, newest
/// change first.
/// </summary>
public static class GetSpecs
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Specs.List, Endpoint).WithName("Get specs").WithSummary("Specs with their progress");

    internal static async Task<Ok<List<SpecItem>>> Endpoint(
        [Description("Only this space (its key).")] string? space,
        [Description("Only specs in this phase.")] SpecPhase? phase,
        [Description("Only specs with an approval waiting for me.")] bool? waitingForMe,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var me = await db.Users.AsNoTracking().SingleAsync(u => u.Id == current.UserId, ct);
        var spaces = (await db.Spaces.AsNoTracking().Include(s => s.Members).ToListAsync(ct))
            .Where(s => SpaceAccess.RoleOf(s, me) is not null)
            .Where(s => string.IsNullOrWhiteSpace(space) || s.Key == Space.NormalizeKey(space))
            .ToDictionary(s => s.Id);
        var ids = spaces.Keys.ToList();

        var query = db.Specs.AsNoTracking().Where(s => ids.Contains(s.SpaceId));
        if (phase is { } wanted)
            query = query.Where(s => s.Phase == wanted);
        if (waitingForMe is true)
            query = query.Where(s => s.Approvals.Any(a => a.ApproverId == me.Id && a.Status == ApprovalStatus.Pending));
        var specs = await query
            .Include(s => s.Requirements)
            .Include(s => s.Tasks)
            .Include(s => s.Approvals.Where(a => a.Status == ApprovalStatus.Pending))
            .AsSplitQuery()
            .OrderByDescending(s => s.UpdatedAt)
            .ToListAsync(ct);

        var people = await db.PeopleAsync(
            [.. specs.Select(s => s.OwnerId), .. specs.SelectMany(s => s.Approvals).Select(a => a.ApproverId)],
            ct
        );
        return TypedResults.Ok(specs.Select(s => s.ToItem(spaces[s.SpaceId], people)).ToList());
    }
}

/// <summary>GET /api/spaces/{spaceKey}/specs/{specKey} - one spec with requirements, tasks, design, approvals and history.</summary>
public static class GetSpec
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Specs.ByKey, Endpoint).WithName("Get spec").WithSummary("A spec with everything in it");

    internal static async Task<Results<Ok<SpecDetail>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.SpecForAsync(spaceKey, specKey, current.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);
        return TypedResults.Ok(await db.SpecDetailAsync(access, ct));
    }
}

/// <summary>One saved version of the design, without its text in the list.</summary>
public sealed record SpecDesignVersionItem(int Number, string? Note, PersonRef Author, DateTimeOffset CreatedAt);

public sealed record SpecDesignVersionDetail(int Number, string Body, string? Note, PersonRef Author, DateTimeOffset CreatedAt);

/// <summary>
/// GET …/specs/{specKey}/design/versions - the versions of the design, newest first;
/// GET …/design/versions/{number} - one of them with its text (to compare or bring back).
/// </summary>
public static class GetSpecDesignVersions
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(ApiEndpoints.Specs.DesignVersions, List).WithName("Get spec design versions").WithSummary("Versions of the design");
        group.MapGet(ApiEndpoints.Specs.DesignVersion, One).WithName("Get spec design version").WithSummary("One version of the design");
    }

    private static async Task<Results<Ok<List<SpecDesignVersionItem>>, ProblemResult>> List(
        string spaceKey,
        string specKey,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.SpecForAsync(spaceKey, specKey, current.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);
        var versions = await db
            .Specs.Where(s => s.Id == access.Spec.Id)
            .SelectMany(s => s.DesignVersions)
            .OrderByDescending(v => v.Number)
            .Select(v => new
            {
                v.Number,
                v.Note,
                v.AuthorId,
                v.CreatedAt,
            })
            .ToListAsync(ct);
        var people = await db.PeopleAsync(versions.Select(v => v.AuthorId), ct);
        return TypedResults.Ok(versions.Select(v => new SpecDesignVersionItem(v.Number, v.Note, people[v.AuthorId], v.CreatedAt)).ToList());
    }

    private static async Task<Results<Ok<SpecDesignVersionDetail>, ProblemResult>> One(
        string spaceKey,
        string specKey,
        int number,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.SpecForAsync(spaceKey, specKey, current.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);
        var version = await db
            .Specs.Where(s => s.Id == access.Spec.Id)
            .SelectMany(s => s.DesignVersions)
            .SingleOrDefaultAsync(v => v.Number == number, ct);
        if (version is null)
            return ProblemResult.From(
                Fail.NotFound(new Problem("spec.design_version_not_found", null, $"There is no design version {number}."))
            );
        var people = await db.PeopleAsync([version.AuthorId], ct);
        return TypedResults.Ok(
            new SpecDesignVersionDetail(version.Number, version.Body, version.Note, people[version.AuthorId], version.CreatedAt)
        );
    }
}

/// <summary>
/// GET …/specs/{specKey}/export - the spec as requirements.md, design.md and tasks.md in a zip;
/// GET …/export/{file} - one of them as text/markdown (for an agent). Made from the database, never read back.
/// </summary>
public static class ExportSpec
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(ApiEndpoints.Specs.Export, Zip).WithName("Export spec").WithSummary("The spec as three Markdown files in a zip");
        group.MapGet(ApiEndpoints.Specs.ExportFile, File).WithName("Export spec file").WithSummary("One Markdown file of the spec");
    }

    private static async Task<Results<FileContentHttpResult, ProblemResult>> Zip(
        string spaceKey,
        string specKey,
        CurrentUser current,
        WikiDbContext db,
        TimeProvider clock,
        AuditLog audit,
        CancellationToken ct
    )
    {
        var found = await ExportAsync(db, spaceKey, specKey, current.UserId, clock, ct);
        if (!found.TryGet(out var export, out var failure))
            return ProblemResult.From(failure);
        await audit.RecordNowAsync(
            current.UserId,
            AuditKind.Download,
            $"spec {spaceKey.ToUpperInvariant()}/{specKey.ToUpperInvariant()}",
            "exported as .zip",
            ct
        );
        using var buffer = new MemoryStream();
        await using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var name in SpecExport.FileNames)
            {
                var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                await using var stream = await entry.OpenAsync(ct);
                await stream.WriteAsync(Encoding.UTF8.GetBytes(export.Files.File(name)!), ct);
            }
        return TypedResults.File(buffer.ToArray(), "application/zip", $"{export.Name}.zip");
    }

    private static async Task<Results<FileContentHttpResult, ProblemResult>> File(
        string spaceKey,
        string specKey,
        [Description("requirements.md, design.md or tasks.md")] string file,
        CurrentUser current,
        WikiDbContext db,
        TimeProvider clock,
        AuditLog audit,
        CancellationToken ct
    )
    {
        var found = await ExportAsync(db, spaceKey, specKey, current.UserId, clock, ct);
        if (!found.TryGet(out var export, out var failure))
            return ProblemResult.From(failure);
        if (export.Files.File(file) is not { } text)
            return ProblemResult.From(
                Fail.NotFound(new Problem("spec.export_file_not_found", null, "The files are requirements.md, design.md and tasks.md."))
            );
        await audit.RecordNowAsync(
            current.UserId,
            AuditKind.Download,
            $"spec {spaceKey.ToUpperInvariant()}/{specKey.ToUpperInvariant()}",
            $"exported {file.ToLowerInvariant()}",
            ct
        );
        return TypedResults.File(Encoding.UTF8.GetBytes(text), "text/markdown; charset=utf-8", $"{export.Name}-{file.ToLowerInvariant()}");
    }

    internal static async Task<Result<(SpecExport Files, string Name)>> ExportAsync(
        WikiDbContext db,
        string spaceKey,
        string specKey,
        Guid userId,
        TimeProvider clock,
        CancellationToken ct
    )
    {
        var found = await db.SpecForAsync(spaceKey, specKey, userId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return failure;
        var spec = access.Spec;
        var people = await db.PeopleAsync(spec.Tasks.Select(t => t.AssigneeId).OfType<Guid>(), ct);
        // the design body is on the spec; its versions are not needed here
        var files = SpecMarkdown.Export(spec, access.Space.Key, id => people.GetValueOrDefault(id)?.Login, clock.GetUtcNow());
        return (files, $"{access.Space.Key.ToLowerInvariant()}-{spec.Key.ToLowerInvariant()}");
    }
}
