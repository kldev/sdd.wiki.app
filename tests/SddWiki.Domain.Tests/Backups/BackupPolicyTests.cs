using SddWiki.Domain.Backups;

namespace SddWiki.Domain.Tests.Backups;

public sealed class BackupPolicyTests
{
    // 14 Dec 2026, 01:30 UTC = 02:30 in Warsaw (winter time, UTC+1)
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 1, 30, 0, TimeSpan.Zero);

    private static BackupSettings Settings(bool schedule = true, string at = "02:00", int keepDaily = 30, int keepMonthly = 12)
    {
        var settings = BackupSettings.Empty(Now);
        settings
            .Update(
                new BackupSettingsInput(
                    "http://localhost:9100",
                    "wiki-backups",
                    "us-east-1",
                    "sdd-wiki",
                    "dev",
                    true,
                    schedule,
                    at,
                    null,
                    keepDaily,
                    keepMonthly
                ),
                "protected",
                Now
            )
            .Ok();
        return settings;
    }

    private static Backup Finished(BackupTrigger trigger, DateTimeOffset at, bool monthly = false, bool ok = true)
    {
        var backup = Backup.Start(trigger, null, "sdd-wiki/", at);
        if (ok)
            backup.Succeed(new BackupContents(100, 3, 1, 2), monthly, at.AddMinutes(1));
        else
            backup.Failed("AccessDenied", at.AddMinutes(1));
        return backup;
    }

    [Fact]
    public void The_nightly_backup_is_due_after_its_local_time_once_a_day()
    {
        Assert.True(BackupPolicy.IsDue(Settings(), null, Now));
        Assert.False(BackupPolicy.IsDue(Settings(at: "03:00"), null, Now)); // 02:30 in Warsaw: not yet
        Assert.False(BackupPolicy.IsDue(Settings(), Now.AddMinutes(-20), Now)); // already ran today (02:10 local)
        Assert.True(BackupPolicy.IsDue(Settings(), Now.AddDays(-1), Now)); // yesterday's
        Assert.False(BackupPolicy.IsDue(Settings(schedule: false), null, Now));
        Assert.False(BackupPolicy.IsDue(BackupSettings.Empty(Now), null, Now)); // not configured
    }

    [Fact]
    public void Settings_are_checked_and_the_secret_is_kept_when_not_given_again()
    {
        var settings = Settings();
        Assert.Equal("sdd-wiki/", settings.Prefix);
        var savedAt = settings.SecretSavedAt;

        settings
            .Update(
                new BackupSettingsInput(
                    "https://s3.example.test/",
                    "wiki-backups",
                    "eu-central-1",
                    "",
                    "key2",
                    false,
                    true,
                    "01:15",
                    null,
                    7,
                    0
                ),
                null,
                Now.AddDays(1)
            )
            .Ok();
        Assert.Equal(
            ("https://s3.example.test", "", "protected", savedAt),
            (settings.Endpoint, settings.Prefix, settings.ProtectedSecret, settings.SecretSavedAt)
        );

        var failure = BackupSettings
            .Empty(Now)
            .Update(new BackupSettingsInput("ftp://x", "No_Caps", "", "a//b", "", false, true, "25:00", "Mars/Olympus", 0, -1), null, Now)
            .Failure();
        Assert.Equal(
            [
                "/endpoint",
                "/bucket",
                "/region",
                "/prefix",
                "/accessKeyId",
                "/secretAccessKey",
                "/dailyAt",
                "/timeZone",
                "/keepDaily",
                "/keepMonthly",
            ],
            failure.Problems.Select(p => p.Field)
        );
    }

    [Fact]
    public void Retention_keeps_monthly_backups_longer_and_always_the_newest_one()
    {
        var settings = Settings(keepDaily: 7, keepMonthly: 2);
        var newest = Finished(BackupTrigger.Scheduled, Now.AddDays(-40)); // old, but the only recent success
        var oldDaily = Finished(BackupTrigger.Scheduled, Now.AddDays(-50));
        var monthly = Finished(BackupTrigger.Scheduled, Now.AddDays(-45), monthly: true);
        var oldMonthly = Finished(BackupTrigger.Scheduled, Now.AddMonths(-3), monthly: true);
        var safety = Finished(BackupTrigger.BeforeRestore, Now.AddDays(-60));
        var oldSafety = Finished(BackupTrigger.BeforeRestore, Now.AddDays(-91));
        var failed = Finished(BackupTrigger.Manual, Now.AddDays(-30), ok: false);
        var running = Backup.Start(BackupTrigger.Manual, null, "", Now.AddDays(-100));

        var expired = BackupPolicy.Expired(settings, [newest, oldDaily, monthly, oldMonthly, safety, oldSafety, failed, running], Now);

        Assert.Equal([oldDaily, oldMonthly, oldSafety, failed], expired);
    }

    [Fact]
    public void A_restore_needs_a_successful_backup_and_the_typed_space_key()
    {
        var ok = Finished(BackupTrigger.Scheduled, Now);
        Assert.Equal("restore.confirmation", RestoreRun.Start(ok, "plt", "plt", Guid.NewGuid(), Now).Failure().Problems[0].Code);
        Assert.Equal("PLT", RestoreRun.Start(ok, "plt", "PLT", Guid.NewGuid(), Now).Ok().SpaceKey);
        Assert.Equal(
            "backup.not_restorable",
            RestoreRun.Start(Finished(BackupTrigger.Manual, Now, ok: false), "PLT", "PLT", Guid.NewGuid(), Now).Failure().Problems[0].Code
        );
    }
}
