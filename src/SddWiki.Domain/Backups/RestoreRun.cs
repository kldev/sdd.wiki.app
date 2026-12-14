namespace SddWiki.Domain.Backups;

/// <summary>What a finished restore did, shown on the screen and written to the audit log.</summary>
public sealed record RestoreSummary(
    int PagesRestored,
    int PagesCreated,
    int PagesRemoved,
    int PagesUnchanged,
    int Members,
    int MembersSkipped
)
{
    public override string ToString() =>
        $"{PagesRestored} page(s) restored, {PagesCreated} recreated, {PagesRemoved} removed, {PagesUnchanged} unchanged; "
        + $"{Members} member(s) set"
        + (MembersSkipped > 0 ? $", {MembersSkipped} skipped (no such account)" : "");
}

/// <summary>
/// Bringing one space back from a backup. A safety backup is made first; when it fails, nothing is restored. The
/// restore itself is one transaction. Accounts and passwords never change.
/// </summary>
public sealed class RestoreRun
{
    private RestoreRun() { } // EF Core

    public Guid Id { get; private init; }
    public Guid BackupId { get; private init; }
    public Guid? SafetyBackupId { get; private set; }
    public string SpaceKey { get; private init; } = "";
    public Guid StartedById { get; private init; }
    public DateTimeOffset StartedAt { get; private init; }
    public DateTimeOffset? FinishedAt { get; private set; }
    public BackupStatus Status { get; private set; }
    public string? Summary { get; private set; }
    public string? Error { get; private set; }

    /// <summary>The person typed the space key to confirm; the backup must have succeeded.</summary>
    public static Result<RestoreRun> Start(Backup backup, string? spaceKey, string? confirmation, Guid startedById, DateTimeOffset now)
    {
        var key = (spaceKey ?? "").Trim().ToUpperInvariant();
        if (backup.Status != BackupStatus.Succeeded)
            return Fail.Conflict(new Problem("backup.not_restorable", null, "Only a successful backup can be restored."));
        if (key.Length == 0)
            return Fail.Invalid(new Problem("restore.space_required", "/spaceKey", "Choose the space to restore."));
        if (!string.Equals((confirmation ?? "").Trim(), key, StringComparison.Ordinal))
            return Fail.Invalid(new Problem("restore.confirmation", "/confirmation", $"Type {key} to confirm."));
        return new RestoreRun
        {
            Id = Guid.CreateVersion7(now),
            BackupId = backup.Id,
            SpaceKey = key,
            StartedById = startedById,
            StartedAt = now,
            Status = BackupStatus.Running,
        };
    }

    public void SafetyBackupMade(Guid backupId) => SafetyBackupId = backupId;

    public void Succeed(RestoreSummary summary, DateTimeOffset now) =>
        (Status, FinishedAt, Summary) = (BackupStatus.Succeeded, now, summary.ToString());

    public void Failed(string error, DateTimeOffset now) =>
        (Status, FinishedAt, Error) = (BackupStatus.Failed, now, error.Length <= 2000 ? error : error[..1999] + "…");
}
