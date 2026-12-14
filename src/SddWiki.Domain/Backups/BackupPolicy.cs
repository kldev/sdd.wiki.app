namespace SddWiki.Domain.Backups;

/// <summary>When the nightly backup is due and which backups retention removes - plain rules, no I/O.</summary>
public static class BackupPolicy
{
    /// <summary>
    /// Due when the schedule is on, today's time (in the settings' zone) has passed and no scheduled backup started
    /// today. A backup missed while the server was down runs once when it comes back the same day.
    /// </summary>
    public static bool IsDue(BackupSettings settings, DateTimeOffset? lastScheduledStart, DateTimeOffset now)
    {
        if (!settings.ScheduleEnabled || !settings.IsConfigured)
            return false;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var local = TimeZoneInfo.ConvertTime(now, zone);
        if (TimeOnly.FromDateTime(local.DateTime) < settings.DailyAt)
            return false;
        return lastScheduledStart is not { } last
            || DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(last, zone).DateTime) < DateOnly.FromDateTime(local.DateTime);
    }

    /// <summary>The first successful scheduled backup of its month (in the settings' zone) becomes the monthly one.</summary>
    public static bool IsMonthly(BackupSettings settings, IEnumerable<Backup> earlierThisMonth) =>
        !earlierThisMonth.Any(b => b is { Trigger: BackupTrigger.Scheduled, Status: BackupStatus.Succeeded, Monthly: true });

    /// <summary>
    /// Finished backups past their time: daily (scheduled and manual) after KeepDaily days, monthly after KeepMonthly
    /// months, safety backups after 90 days, failed ones after KeepDaily days. The newest successful backup always stays.
    /// </summary>
    public static IReadOnlyList<Backup> Expired(BackupSettings settings, IReadOnlyCollection<Backup> backups, DateTimeOffset now)
    {
        var newest = backups.Where(b => b.Status == BackupStatus.Succeeded).MaxBy(b => b.StartedAt);
        return backups
            .Where(b => b.Status != BackupStatus.Running && b != newest)
            .Where(b =>
                b switch
                {
                    { Monthly: true } => b.StartedAt < now.AddMonths(-settings.KeepMonthly),
                    { Trigger: BackupTrigger.BeforeRestore } => b.StartedAt < now.AddDays(-BackupSettings.KeepBeforeRestoreDays),
                    _ => b.StartedAt < now.AddDays(-settings.KeepDaily),
                }
            )
            .ToList();
    }
}
