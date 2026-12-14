using System.Text;
using System.Text.Json;
using Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Pages;

public enum UploadOutcome
{
    Created,
    Replaced,
    Unchanged,
    Skipped,
    Rejected,
}

public sealed record UploadedItem(
    string SourcePath,
    string TargetPath,
    UploadDecision Decision,
    UploadOutcome Outcome,
    string? RejectedBecause,
    Guid? PageId,
    int? Version
);

/// <summary>
/// Uploading .md files or a whole folder into a space (Editor).
/// POST /api/spaces/{spaceKey}/uploads/plan {"folder","files":[{"relativePath","size"}],"choices"} - the plan, nothing
/// saved: new, replace, keep both, skip or rejected for every file.
/// POST /api/spaces/{spaceKey}/uploads (multipart: folder, note, choices as JSON, files named by their relative path)
/// - the plan computed again from the space as it is now and carried out in one transaction.
/// </summary>
public static class Uploads
{
    /// <summary>Request body limit of an upload: 1000 files of a few KB fit easily, a stray video does not.</summary>
    private const long MaxRequestBytes = 64L * 1024 * 1024;

    public sealed record PlanRequest(string? Folder, IReadOnlyList<UploadFile>? Files, Dictionary<string, UploadDecision>? Choices);

    /// <summary>One file read from the request: null content when it is too large or not UTF-8 text.</summary>
    public sealed record IncomingFile(string RelativePath, long Size, string? Content);

    public sealed record Command(
        Guid AuthorId,
        string SpaceKey,
        string? Folder,
        string? Note,
        IReadOnlyList<IncomingFile> Files,
        Dictionary<string, UploadDecision>? Choices
    ) : ICommand<Result<List<UploadedItem>>>;

    internal static void Map(RouteGroupBuilder group)
    {
        group.MapPost(ApiEndpoints.Spaces.UploadPlan, Plan).WithName("Plan upload").WithSummary("What an upload would do");
        group
            .MapPost(ApiEndpoints.Spaces.Upload, Upload)
            // the session cookie is SameSite=Lax: another site's form cannot send it with a POST
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .WithName("Upload files")
            .WithSummary("Upload .md files or a folder");
    }

    private static async Task<Results<Ok<IReadOnlyList<UploadItem>>, ProblemResult>> Plan(
        string spaceKey,
        PlanRequest request,
        CurrentUser me,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var access = await db.SpaceWithRoleAsync(spaceKey, me.UserId, SpaceRole.Editor, ct);
        if (!access.TryGet(out var found, out var failure))
            return ProblemResult.From(failure);
        var existing = await db.ExistingPagesAsync(found.Space.Id, ct);
        return UploadPlan.Make(request.Folder, request.Files ?? [], existing, request.Choices).ToOk();
    }

    private static async Task<Results<Ok<List<UploadedItem>>, ProblemResult>> Upload(
        string spaceKey,
        HttpRequest http,
        CurrentUser me,
        ISender sender,
        IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions> json,
        CancellationToken ct
    )
    {
        if (!http.HasFormContentType)
            return ProblemResult.From(Fail.Invalid(new Problem("upload.not_multipart", null, "Send the files as multipart/form-data.")));
        var form = await http.ReadFormAsync(ct);

        Dictionary<string, UploadDecision>? choices = null;
        if (form["choices"].FirstOrDefault() is { Length: > 0 } choicesJson)
        {
            try
            {
                choices = JsonSerializer.Deserialize<Dictionary<string, UploadDecision>>(choicesJson, json.Value.SerializerOptions);
            }
            catch (JsonException)
            {
                return ProblemResult.From(
                    Fail.Invalid(new Problem("upload.choices_invalid", "/choices", "Choices: a JSON object of path to decision."))
                );
            }
        }

        var files = new List<IncomingFile>(form.Files.Count);
        foreach (var file in form.Files)
            files.Add(
                new IncomingFile(file.FileName, file.Length, file.Length <= Page.MaxContentBytes ? await ReadTextAsync(file, ct) : null)
            );

        var command = new Command(me.UserId, spaceKey, form["folder"].FirstOrDefault(), form["note"].FirstOrDefault(), files, choices);
        return (await sender.Send(command, ct)).ToOk();
    }

    /// <summary>UTF-8 text without a byte order mark; anything else is not a Markdown page (null).</summary>
    private static async Task<string?> ReadTextAsync(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        try
        {
            var text = new UTF8Encoding(false, true).GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            return text.TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<List<UploadedItem>>>
    {
        public async ValueTask<Result<List<UploadedItem>>> Handle(Command command, CancellationToken cancellationToken)
        {
            var access = await db.SpaceWithRoleAsync(command.SpaceKey, command.AuthorId, SpaceRole.Editor, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;
            var space = found.Space;

            var existing = await db.ExistingPagesAsync(space.Id, cancellationToken);
            var planned = UploadPlan.Make(
                command.Folder,
                command.Files.Select(f => new UploadFile(f.RelativePath, f.Size)).ToList(),
                existing,
                command.Choices
            );
            if (!planned.TryGet(out var plan, out failure))
                return failure;

            var now = clock.GetUtcNow();
            var results = new List<UploadedItem>(plan.Count);
            for (var i = 0; i < plan.Count; i++)
            {
                var item = plan[i];
                var content = command.Files[i].Content;
                if (item.Decision is UploadDecision.Rejected || (content is null && item.Decision is not UploadDecision.Skip))
                {
                    results.Add(Result(item, UploadOutcome.Rejected, null, null, item.RejectedBecause ?? "The file is not UTF-8 text."));
                    continue;
                }
                var note = string.IsNullOrWhiteSpace(command.Note) ? $"Uploaded {ContentPath.FileName(item.SourcePath)}" : command.Note;
                var edit = new PageEdit(content, note, command.AuthorId, now, VersionOrigin.Upload);
                switch (item.Decision)
                {
                    case UploadDecision.Skip:
                        results.Add(Result(item, UploadOutcome.Skipped, item.ExistingPageId, item.ExistingVersion));
                        break;
                    case UploadDecision.Replace:
                        var page = await db.Pages.Include(p => p.Links).SingleAsync(p => p.Id == item.ExistingPageId, cancellationToken);
                        if (!page.Save(page.CurrentVersion, page.Content, space.Key, edit).TryGet(out var outcome, out failure))
                            return failure;
                        if (outcome.NewVersion is { } version)
                            db.PageVersions.Add(version);
                        results.Add(
                            Result(
                                item,
                                outcome.NewVersion is null ? UploadOutcome.Unchanged : UploadOutcome.Replaced,
                                page.Id,
                                page.CurrentVersion
                            )
                        );
                        break;
                    default: // New, KeepBoth
                        if (!Page.Create(space.Id, space.Key, item.TargetPath, edit).TryGet(out var created, out failure))
                            return failure;
                        db.Pages.Add(created.Page);
                        db.PageVersions.Add(created.Version);
                        await db.DropFoldersAboveAsync(space.Id, created.Page.Path, cancellationToken);
                        results.Add(Result(item, UploadOutcome.Created, created.Page.Id, 1));
                        break;
                }
            }

            // a page saved by someone else meanwhile makes the whole upload a conflict: upload again to see the new plan
            if (!(await db.SaveVersionAsync(0, cancellationToken)).TryGet(out _, out failure))
                return failure;
            var count = (UploadOutcome outcome) => results.Count(r => r.Outcome == outcome);
            audit.Record(
                command.AuthorId,
                AuditKind.Upload,
                $"{space.Key.ToLowerInvariant()}/{command.Folder}".TrimEnd('/') + "/",
                $"{results.Count} file(s): {count(UploadOutcome.Created)} new, {count(UploadOutcome.Replaced)} replaced, "
                    + $"{count(UploadOutcome.Unchanged)} unchanged, {count(UploadOutcome.Skipped)} skipped, {count(UploadOutcome.Rejected)} rejected"
            );
            return results;
        }

        private static UploadedItem Result(UploadItem item, UploadOutcome outcome, Guid? pageId, int? version, string? because = null) =>
            new(item.SourcePath, item.TargetPath, item.Decision, outcome, because, pageId, version);
    }

    extension(WikiDbContext db)
    {
        private async Task<List<ExistingPage>> ExistingPagesAsync(Guid spaceId, CancellationToken ct) =>
            await db
                .Pages.AsNoTracking()
                .Where(p => p.SpaceId == spaceId && p.DeletedAt == null)
                .Select(p => new ExistingPage(p.Id, p.Path, p.CurrentVersion))
                .ToListAsync(ct);
    }
}
