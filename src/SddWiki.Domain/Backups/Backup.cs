namespace SddWiki.Domain.Backups;

public enum BackupTrigger
{
    Scheduled,
    Manual,

    /// <summary>The safety backup made just before a restore.</summary>
    BeforeRestore,
}

public enum BackupStatus
{
    Running,
    Succeeded,
    Failed,
}

/// <summary>Counts read while the archive is written.</summary>
public sealed record BackupContents(long Size, int Files, int Spaces, int Pages);

/// <summary>
/// One run of a backup. At most one runs at a time (a unique index on the running one). Once finished it does not
/// change; retention deletes the object in the bucket and the row.
/// </summary>
public sealed class Backup
{
    public const int ErrorMaxLength = 2000;

    private Backup() { } // EF Core

    public Guid Id { get; private init; }
    public DateTimeOffset StartedAt { get; private init; }
    public DateTimeOffset? FinishedAt { get; private set; }
    public BackupTrigger Trigger { get; private init; }
    public BackupStatus Status { get; private set; }
    public Guid? StartedById { get; private init; }
    public long? Size { get; private set; }
    public int? Files { get; private set; }
    public int? Spaces { get; private set; }
    public int? Pages { get; private set; }

    /// <summary>
    /// The key of the archive in the bucket, e.g. sdd-wiki/2026-12-14T02-00-00Z-a1b2c3d4.tar.gz: the time sorts the list,
    /// the end of the id keeps two backups of the same second (a safety backup right after a manual one) apart.
    /// </summary>
    public string ObjectKey { get; private init; } = "";

    /// <summary>The first successful scheduled backup of a month: kept for months, not days.</summary>
    public bool Monthly { get; private set; }

    public string? Error { get; private set; }

    public static Backup Start(BackupTrigger trigger, Guid? startedById, string prefix, DateTimeOffset now)
    {
        var id = Guid.CreateVersion7(now);
        return new()
        {
            Id = id,
            StartedAt = now,
            Trigger = trigger,
            Status = BackupStatus.Running,
            StartedById = startedById,
            ObjectKey = $"{prefix}{now.UtcDateTime:yyyy-MM-ddTHH-mm-ss}Z-{id.ToString("N")[^8..]}.tar.gz",
        };
    }

    public void Succeed(BackupContents contents, bool monthly, DateTimeOffset now)
    {
        (Status, FinishedAt, Monthly) = (BackupStatus.Succeeded, now, monthly);
        (Size, Files, Spaces, Pages) = (contents.Size, contents.Files, contents.Spaces, contents.Pages);
    }

    public void Failed(string error, DateTimeOffset now)
    {
        (Status, FinishedAt) = (BackupStatus.Failed, now);
        Error = error.Length <= ErrorMaxLength ? error : error[..(ErrorMaxLength - 1)] + "…";
    }
}
