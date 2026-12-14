using System.ComponentModel;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Backups;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Backups;

/// <summary>
/// Prefill for the S3 form while nothing is saved (Backups:Defaults), e.g. the RustFS of docker compose in
/// development. The secret is used only when the form leaves it empty and none is saved yet.
/// </summary>
public sealed class BackupDefaults
{
    public string? Endpoint { get; set; }
    public string? Bucket { get; set; }
    public string? Region { get; set; }
    public string? Prefix { get; set; }
    public string? AccessKeyId { get; set; }
    public string? SecretAccessKey { get; set; }
    public bool PathStyle { get; set; }
}

public sealed record BackupItem(
    Guid Id,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    BackupTrigger Trigger,
    BackupStatus Status,
    string? StartedBy,
    long? Size,
    int? Files,
    int? Spaces,
    int? Pages,
    bool Monthly,
    string? Error
);

public sealed record RestoreItem(
    Guid Id,
    Guid BackupId,
    string SpaceKey,
    string? StartedBy,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    BackupStatus Status,
    string? Summary,
    string? Error
);

/// <summary>The S3 target and schedule as the form shows them; the secret only as "saved at".</summary>
public sealed record BackupSettingsView(
    bool Saved,
    bool Configured,
    string Endpoint,
    string Bucket,
    string Region,
    string Prefix,
    string AccessKeyId,
    DateTimeOffset? SecretSavedAt,
    [property: Description("A development default secret will be used when the form leaves it empty.")] bool DefaultSecret,
    bool PathStyle,
    bool ScheduleEnabled,
    string DailyAt,
    string TimeZone,
    int KeepDaily,
    int KeepMonthly
);

public sealed record BackupsOverview(List<BackupItem> Backups, List<RestoreItem> Restores, BackupSettingsView Settings);

/// <summary>GET /api/backups - the newest 100 backups, the latest restores and the settings.</summary>
public static class GetBackups
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(ApiEndpoints.Backups.List, List).WithName("Get backups").WithSummary("Backups, restores and the settings");
        group.MapGet(ApiEndpoints.Backups.Settings, Settings).WithName("Get backup settings").WithSummary("The S3 target and schedule");
    }

    private static async Task<Ok<BackupsOverview>> List(
        WikiDbContext db,
        IOptions<BackupDefaults> defaults,
        TimeProvider clock,
        CancellationToken ct
    )
    {
        var people = db.Users.Select(u => new { u.Id, u.Login });
        var backups = await (
            from b in db.Backups.AsNoTracking()
            join u in people on b.StartedById equals u.Id into starters
            from u in starters.DefaultIfEmpty()
            orderby b.StartedAt descending
            select new BackupItem(
                b.Id,
                b.StartedAt,
                b.FinishedAt,
                b.Trigger,
                b.Status,
                u == null ? null : u.Login,
                b.Size,
                b.Files,
                b.Spaces,
                b.Pages,
                b.Monthly,
                b.Error
            )
        )
            .Take(100)
            .ToListAsync(ct);
        var restores = await (
            from r in db.RestoreRuns.AsNoTracking()
            join u in people on r.StartedById equals u.Id into starters
            from u in starters.DefaultIfEmpty()
            orderby r.StartedAt descending
            select new RestoreItem(
                r.Id,
                r.BackupId,
                r.SpaceKey,
                u == null ? null : u.Login,
                r.StartedAt,
                r.FinishedAt,
                r.Status,
                r.Summary,
                r.Error
            )
        )
            .Take(10)
            .ToListAsync(ct);
        return TypedResults.Ok(new BackupsOverview(backups, restores, await ViewAsync(db, defaults.Value, clock, ct)));
    }

    private static async Task<Ok<BackupSettingsView>> Settings(
        WikiDbContext db,
        IOptions<BackupDefaults> defaults,
        TimeProvider clock,
        CancellationToken ct
    ) => TypedResults.Ok(await ViewAsync(db, defaults.Value, clock, ct));

    internal static async Task<BackupSettingsView> ViewAsync(
        WikiDbContext db,
        BackupDefaults defaults,
        TimeProvider clock,
        CancellationToken ct
    )
    {
        var saved = await db.BackupSettings.AsNoTracking().SingleOrDefaultAsync(ct);
        var s = saved ?? BackupSettings.Empty(clock.GetUtcNow());
        return saved is null
            ? new BackupSettingsView(
                false,
                false,
                defaults.Endpoint ?? "",
                defaults.Bucket ?? "",
                defaults.Region ?? "us-east-1",
                (defaults.Prefix ?? "sdd-wiki").Trim('/') is { Length: > 0 } prefix ? prefix + "/" : "",
                defaults.AccessKeyId ?? "",
                null,
                !string.IsNullOrEmpty(defaults.SecretAccessKey),
                defaults.PathStyle,
                true,
                s.DailyAt.ToString("HH:mm"),
                s.TimeZone,
                s.KeepDaily,
                s.KeepMonthly
            )
            : new BackupSettingsView(
                true,
                s.IsConfigured,
                s.Endpoint,
                s.Bucket,
                s.Region,
                s.Prefix,
                s.AccessKeyId,
                s.SecretSavedAt,
                false,
                s.PathStyle,
                s.ScheduleEnabled,
                s.DailyAt.ToString("HH:mm"),
                s.TimeZone,
                s.KeepDaily,
                s.KeepMonthly
            );
    }
}

/// <summary>PUT /api/backups/settings - the S3 target and the schedule; an empty secret keeps the saved one.</summary>
public static class UpdateBackupSettings
{
    public sealed record Request(
        string? Endpoint,
        string? Bucket,
        string? Region,
        string? Prefix,
        string? AccessKeyId,
        [property: Description("Empty: keep the saved one.")] string? SecretAccessKey,
        bool PathStyle,
        bool ScheduleEnabled,
        [property: Description("HH:mm")] string? DailyAt,
        string? TimeZone,
        int KeepDaily,
        int KeepMonthly
    );

    public sealed record Command(Guid ActorId, Request Settings) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Backups.Settings, Endpoint)
            .WithName("Update backup settings")
            .WithSummary("Save the S3 target and schedule");

    private static async Task<Results<Ok<BackupSettingsView>, ProblemResult>> Endpoint(
        Request request,
        CurrentUser me,
        ISender sender,
        WikiDbContext db,
        IOptions<BackupDefaults> defaults,
        TimeProvider clock,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(me.UserId, request), ct);
        return result.TryGet(out _, out var failure)
            ? TypedResults.Ok(await GetBackups.ViewAsync(db, defaults.Value, clock, ct))
            : ProblemResult.From(failure);
    }

    public sealed class Handler(
        WikiDbContext db,
        BackupSecretProtector secrets,
        IOptions<BackupDefaults> defaults,
        TimeProvider clock,
        AuditLog audit
    ) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var now = clock.GetUtcNow();
            var settings = await db.BackupSettings.SingleOrDefaultAsync(cancellationToken);
            if (settings is null)
            {
                settings = BackupSettings.Empty(now);
                db.BackupSettings.Add(settings);
            }
            var r = command.Settings;
            var typed = string.IsNullOrWhiteSpace(r.SecretAccessKey) ? null : r.SecretAccessKey.Trim();
            // the development default fills only the first save
            typed ??=
                settings.ProtectedSecret is null && !string.IsNullOrEmpty(defaults.Value.SecretAccessKey)
                    ? defaults.Value.SecretAccessKey
                    : null;
            var input = new BackupSettingsInput(
                r.Endpoint,
                r.Bucket,
                r.Region,
                r.Prefix,
                r.AccessKeyId,
                r.PathStyle,
                r.ScheduleEnabled,
                r.DailyAt,
                r.TimeZone,
                r.KeepDaily,
                r.KeepMonthly
            );
            return settings
                .Update(input, typed is null ? null : secrets.Protect(typed), now)
                .Map(done =>
                {
                    audit.Record(
                        command.ActorId,
                        AuditKind.Settings,
                        "backups",
                        $"s3 {settings.Endpoint}/{settings.Bucket}/{settings.Prefix}, "
                            + (settings.ScheduleEnabled ? $"daily at {settings.DailyAt:HH:mm} {settings.TimeZone}" : "schedule off")
                            + $", keep {settings.KeepDaily} days / {settings.KeepMonthly} months"
                            + (typed is null ? "" : ", new secret")
                    );
                    return done;
                });
        }
    }
}

/// <summary>POST /api/backups/settings/test - tries the saved target: bucket, write, read, delete.</summary>
public static class TestBackupStorage
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Backups.Test, Endpoint).WithName("Test backup storage").WithSummary("Try the saved S3 target");

    private static async Task<Results<Ok<List<StorageCheck>>, ProblemResult>> Endpoint(
        WikiDbContext db,
        BackupStorage storage,
        CancellationToken ct
    )
    {
        var settings = await db.BackupSettings.AsNoTracking().SingleOrDefaultAsync(ct);
        if (settings is not { IsConfigured: true })
            return ProblemResult.From(Fail.Conflict(new Problem("backup.not_configured", null, "Save the S3 target first.")));
        return TypedResults.Ok(await storage.TestAsync(settings, ct));
    }
}

/// <summary>POST /api/backups - a backup now; it runs in the background, the list shows when it ends.</summary>
public static class StartBackup
{
    public sealed record Command(Guid ActorId) : ICommand<Result<Guid>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Backups.List, Endpoint).WithName("Start backup").WithSummary("Run a backup now");

    private static async Task<Results<Accepted<Guid>, ProblemResult>> Endpoint(
        CurrentUser me,
        ISender sender,
        BackupJobs jobs,
        CancellationToken ct
    )
    {
        var started = await sender.Send(new Command(me.UserId), ct);
        if (!started.TryGet(out var id, out var failure))
            return ProblemResult.From(failure);
        jobs.Enqueue(new BackupJob(id, false)); // after the commit: the worker sees the row
        return TypedResults.Accepted((string?)null, id);
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Guid>>
    {
        public async ValueTask<Result<Guid>> Handle(Command command, CancellationToken cancellationToken)
        {
            var settings = await db.BackupSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
            if (settings is not { IsConfigured: true })
                return Fail.Conflict(new Problem("backup.not_configured", null, "Save the S3 target before the first backup."));
            if (await db.Backups.AnyAsync(b => b.Status == BackupStatus.Running, cancellationToken))
                return Running();
            var backup = Backup.Start(BackupTrigger.Manual, command.ActorId, settings.Prefix, clock.GetUtcNow());
            db.Backups.Add(backup);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                return Running(); // started by someone else in the same moment (the unique index)
            }
            return backup.Id;
        }

        private static Failure Running() => Fail.Conflict(new Problem("backup.running", null, "A backup is running: wait until it ends."));
    }
}

/// <summary>GET /api/backups/{id}/download - the archive from the bucket.</summary>
public static class DownloadBackup
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Backups.Download, Endpoint).WithName("Download backup").WithSummary("The backup archive (.tar.gz)");

    private static async Task<Results<PushStreamHttpResult, ProblemResult>> Endpoint(
        Guid backupId,
        CurrentUser me,
        WikiDbContext db,
        BackupStorage storage,
        AuditLog audit,
        CancellationToken ct
    )
    {
        var backup = await db.Backups.AsNoTracking().SingleOrDefaultAsync(b => b.Id == backupId, ct);
        var settings = await db.BackupSettings.AsNoTracking().SingleOrDefaultAsync(ct);
        if (backup is not { Status: BackupStatus.Succeeded } || settings is not { IsConfigured: true })
            return ProblemResult.From(Fail.NotFound(new Problem("backup.not_found", null, "There is no such finished backup.")));
        await audit.RecordNowAsync(
            me.UserId,
            AuditKind.Download,
            $"backup {backup.StartedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC",
            "archive as .tar.gz",
            ct
        );
        var name = Path.GetFileName(backup.ObjectKey);
        return TypedResults.Stream(
            stream => storage.DownloadAsync(settings, backup.ObjectKey, stream, ct),
            "application/gzip",
            "sdd-wiki-" + name
        );
    }
}

/// <summary>POST /api/backups/{id}/restore - brings one space back; a safety backup is made first, in the background.</summary>
public static class StartRestore
{
    public sealed record Request(
        [property: Description("The space to restore.")] string? SpaceKey,
        [property: Description("The space key typed again.")] string? Confirmation
    );

    public sealed record Command(Guid ActorId, Guid BackupId, Request Restore) : ICommand<Result<Guid>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Backups.Restore, Endpoint)
            .WithName("Restore space from backup")
            .WithSummary("Restore one space from a backup");

    private static async Task<Results<Accepted<Guid>, ProblemResult>> Endpoint(
        Guid backupId,
        Request request,
        CurrentUser me,
        ISender sender,
        BackupJobs jobs,
        CancellationToken ct
    )
    {
        var started = await sender.Send(new Command(me.UserId, backupId, request), ct);
        if (!started.TryGet(out var id, out var failure))
            return ProblemResult.From(failure);
        jobs.Enqueue(new BackupJob(id, true));
        return TypedResults.Accepted((string?)null, id);
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Guid>>
    {
        public async ValueTask<Result<Guid>> Handle(Command command, CancellationToken cancellationToken)
        {
            var backup = await db.Backups.AsNoTracking().SingleOrDefaultAsync(b => b.Id == command.BackupId, cancellationToken);
            if (backup is null)
                return Fail.NotFound(new Problem("backup.not_found", null, "There is no such backup."));
            if (
                await db.Backups.AnyAsync(b => b.Status == BackupStatus.Running, cancellationToken)
                || await db.RestoreRuns.AnyAsync(r => r.Status == BackupStatus.Running, cancellationToken)
            )
                return Fail.Conflict(new Problem("backup.running", null, "A backup or a restore is running: wait until it ends."));
            var started = RestoreRun.Start(
                backup,
                command.Restore.SpaceKey,
                command.Restore.Confirmation,
                command.ActorId,
                clock.GetUtcNow()
            );
            if (!started.TryGet(out var run, out var failure))
                return failure;
            db.RestoreRuns.Add(run);
            audit.Record(
                command.ActorId,
                AuditKind.Restore,
                $"space {run.SpaceKey}",
                $"started from the backup of {backup.StartedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC; a safety backup is made first"
            );
            return run.Id;
        }
    }
}

/// <summary>Backups and restores (/api/backups), for an admin or the owner.</summary>
internal sealed class BackupsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Backups").RequireAuthorization(WikiPolicies.Admin);
        GetBackups.Map(group);
        UpdateBackupSettings.Map(group);
        TestBackupStorage.Map(group);
        StartBackup.Map(group);
        DownloadBackup.Map(group);
        StartRestore.Map(group);
    }
}
