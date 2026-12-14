using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Features.Audit;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Backups;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Backups;

/// <summary>A backup or a restore waiting for the worker; its row is already saved as Running.</summary>
public sealed record BackupJob(Guid Id, bool IsRestore);

/// <summary>The jobs waiting for the worker: hands work from the endpoints (after their transaction committed) to the one worker.</summary>
public sealed class BackupJobs
{
    private readonly Channel<BackupJob> _jobs = Channel.CreateUnbounded<BackupJob>(new UnboundedChannelOptions { SingleReader = true });

    public ChannelReader<BackupJob> Reader => _jobs.Reader;

    public void Enqueue(BackupJob job) => _jobs.Writer.TryWrite(job);
}

/// <summary>Runs one backup or restore start to end, each step in its own scope.</summary>
public sealed class BackupRunner(IServiceScopeFactory scopes, BackupStorage storage, TimeProvider clock, ILogger<BackupRunner> log)
{
    public async Task RunBackupAsync(Guid backupId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var audit = scope.ServiceProvider.GetRequiredService<AuditLog>();
        var backup = await db.Backups.SingleOrDefaultAsync(b => b.Id == backupId && b.Status == BackupStatus.Running, ct);
        if (backup is null)
            return;
        var via = backup.Trigger == BackupTrigger.Scheduled ? AuditVia.System : AuditVia.Web;
        var target = $"backup {backup.StartedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC";
        var temp = Path.Combine(Path.GetTempPath(), $"sddwiki-backup-{backup.Id:N}.tar.gz");
        try
        {
            var settings = await db.BackupSettings.AsNoTracking().SingleOrDefaultAsync(ct);
            if (settings is not { IsConfigured: true })
                throw new InvalidOperationException("Backups are not set up: save the S3 target first.");
            BackupContents contents;
            await using (var file = File.Create(temp))
                contents = await BackupArchive.WriteAsync(db, file, clock.GetUtcNow(), ct);
            await storage.UploadAsync(settings, backup.ObjectKey, temp, ct);

            var monthly = backup.Trigger == BackupTrigger.Scheduled && await IsFirstOfMonthAsync(db, settings, backup, ct);
            backup.Succeed(contents, monthly, clock.GetUtcNow());
            audit.Record(
                backup.StartedById,
                AuditKind.Backup,
                target,
                $"{backup.Trigger}: {contents.Spaces} space(s), {contents.Pages} page(s), {contents.Files} file(s), {contents.Size:N0} bytes"
                    + (monthly ? ", kept as monthly" : ""),
                via: via
            );
            await db.SaveChangesAsync(ct);
            await RetentionAsync(db, settings, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.BackupFailed(e, backup.Id);
            db.ChangeTracker.Clear();
            var failed = await db.Backups.SingleAsync(b => b.Id == backup.Id, CancellationToken.None);
            failed.Failed(BackupStorage.Describe(e), clock.GetUtcNow());
            audit.Record(
                backup.StartedById,
                AuditKind.Backup,
                target,
                $"{backup.Trigger} failed: {failed.Error}",
                AuditResult.Refused,
                via: via
            );
            await db.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public async Task RunRestoreAsync(Guid runId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var audit = scope.ServiceProvider.GetRequiredService<AuditLog>();
        var run = await db.RestoreRuns.SingleOrDefaultAsync(r => r.Id == runId && r.Status == BackupStatus.Running, ct);
        if (run is null)
            return;
        var target = $"space {run.SpaceKey}";
        try
        {
            var settings = await db.BackupSettings.AsNoTracking().SingleAsync(ct);
            var source = await db.Backups.AsNoTracking().SingleAsync(b => b.Id == run.BackupId, ct);

            // 1. the safety backup; a running backup blocks it (the unique index), and then nothing is restored
            var safety = Backup.Start(BackupTrigger.BeforeRestore, run.StartedById, settings.Prefix, clock.GetUtcNow());
            db.Backups.Add(safety);
            run.SafetyBackupMade(safety.Id);
            await db.SaveChangesAsync(ct);
            await RunBackupAsync(safety.Id, ct);
            var made = await db.Backups.AsNoTracking().SingleAsync(b => b.Id == safety.Id, ct);
            if (made.Status != BackupStatus.Succeeded)
                throw new InvalidOperationException($"The safety backup failed, so nothing was restored: {made.Error}");

            // 2. the source archive
            BackupData data;
            await using (
                var buffer = new FileStream(
                    Path.GetTempFileName(),
                    FileMode.Create,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    81920,
                    FileOptions.DeleteOnClose
                )
            )
            {
                await storage.DownloadAsync(settings, source.ObjectKey, buffer, ct);
                buffer.Position = 0;
                data = await BackupArchive.ReadDataAsync(buffer, ct);
            }
            var space = data.Spaces.SingleOrDefault(s => s.Key == run.SpaceKey)
                ?? throw new InvalidOperationException($"The backup has no space {run.SpaceKey}.");

            // 3. one transaction: all of it or nothing
            var note = $"Restored from the backup of {source.StartedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC";
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var summary = await SpaceRestore.ApplyAsync(db, space, run.StartedById, note, clock.GetUtcNow(), ct);
            run.Succeed(summary, clock.GetUtcNow());
            audit.Record(
                run.StartedById,
                AuditKind.Restore,
                target,
                $"from the backup of {source.StartedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC: {summary}",
                via: AuditVia.Web
            );
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.RestoreFailed(e, run.Id);
            db.ChangeTracker.Clear();
            var failed = await db.RestoreRuns.SingleAsync(r => r.Id == run.Id, CancellationToken.None);
            failed.Failed(
                e is DbUpdateException ? "A backup is running: try again when it has finished." : BackupStorage.Describe(e),
                clock.GetUtcNow()
            );
            audit.Record(run.StartedById, AuditKind.Restore, target, $"failed: {failed.Error}", AuditResult.Refused, via: AuditVia.Web);
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>Removes expired backups from the bucket and the list; a delete that fails is retried next time.</summary>
    private async Task RetentionAsync(WikiDbContext db, BackupSettings settings, CancellationToken ct)
    {
        var all = await db.Backups.ToListAsync(ct);
        foreach (var expired in BackupPolicy.Expired(settings, all, clock.GetUtcNow()))
            try
            {
                if (expired.Status == BackupStatus.Succeeded)
                    await storage.DeleteAsync(settings, expired.ObjectKey, ct);
                db.Backups.Remove(expired);
                await db.SaveChangesAsync(ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.RetentionFailed(e, expired.Id);
            }
    }

    private static async Task<bool> IsFirstOfMonthAsync(WikiDbContext db, BackupSettings settings, Backup backup, CancellationToken ct)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var local = TimeZoneInfo.ConvertTime(backup.StartedAt, zone);
        var monthStart = new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, local.Offset);
        return !await db.Backups.AnyAsync(b => b.Monthly && b.StartedAt >= monthStart && b.Id != backup.Id, ct);
    }
}

/// <summary>
/// The one background worker: runs queued backups and restores one after another, starts the nightly backup when it is
/// due (checked every minute) and, at start, marks work left Running by a stopped app as failed.
/// </summary>
public sealed class BackupWorker(
    BackupJobs queue,
    BackupRunner runner,
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<BackupWorker> log
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await FailInterruptedAsync(stoppingToken);
        var schedule = ScheduleAsync(stoppingToken);
        await foreach (var job in queue.Reader.ReadAllAsync(stoppingToken))
            try
            {
                if (job.IsRestore)
                    await runner.RunRestoreAsync(job.Id, stoppingToken);
                else
                    await runner.RunBackupAsync(job.Id, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.JobCrashed(e, job.Id);
            }
        await schedule;
    }

    private async Task ScheduleAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        while (await timer.WaitForNextTickAsync(ct))
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
                var settings = await db.BackupSettings.AsNoTracking().SingleOrDefaultAsync(ct);
                if (settings is null)
                    continue;
                var last = await db
                    .Backups.Where(b => b.Trigger == BackupTrigger.Scheduled)
                    .OrderByDescending(b => b.StartedAt)
                    .Select(b => (DateTimeOffset?)b.StartedAt)
                    .FirstOrDefaultAsync(ct);
                if (!BackupPolicy.IsDue(settings, last, clock.GetUtcNow()))
                    continue;
                var backup = Backup.Start(BackupTrigger.Scheduled, null, settings.Prefix, clock.GetUtcNow());
                db.Backups.Add(backup);
                await db.SaveChangesAsync(ct);
                queue.Enqueue(new BackupJob(backup.Id, false));
            }
            catch (DbUpdateException)
            {
                // another backup is running: the next minute tries again
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.ScheduleFailed(e);
            }
    }

    private async Task FailInterruptedAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
            var now = clock.GetUtcNow();
            foreach (var backup in await db.Backups.Where(b => b.Status == BackupStatus.Running).ToListAsync(ct))
                backup.Failed("Interrupted: the app stopped while the backup ran.", now);
            foreach (var run in await db.RestoreRuns.Where(r => r.Status == BackupStatus.Running).ToListAsync(ct))
                run.Failed("Interrupted: the app stopped while the restore ran; nothing was changed.", now);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.InterruptedCheckFailed(e);
        }
    }
}

internal static partial class BackupLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Backup {BackupId} failed.")]
    public static partial void BackupFailed(this ILogger logger, Exception exception, Guid backupId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Restore {RunId} failed.")]
    public static partial void RestoreFailed(this ILogger logger, Exception exception, Guid runId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Retention could not remove backup {BackupId}; it is tried again after the next backup."
    )]
    public static partial void RetentionFailed(this ILogger logger, Exception exception, Guid backupId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Backup job {JobId} crashed.")]
    public static partial void JobCrashed(this ILogger logger, Exception exception, Guid jobId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The backup schedule check failed.")]
    public static partial void ScheduleFailed(this ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not check for interrupted backups (is the database migrated?).")]
    public static partial void InterruptedCheckFailed(this ILogger logger, Exception exception);
}
