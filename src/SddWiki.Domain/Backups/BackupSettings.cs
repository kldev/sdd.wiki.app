namespace SddWiki.Domain.Backups;

/// <summary>What an admin types on the Backups screen; the secret is passed separately (already protected).</summary>
public sealed record BackupSettingsInput(
    string? Endpoint,
    string? Bucket,
    string? Region,
    string? Prefix,
    string? AccessKeyId,
    bool PathStyle,
    bool ScheduleEnabled,
    string? DailyAt,
    string? TimeZone,
    int KeepDaily,
    int KeepMonthly
);

/// <summary>
/// Where backups go (any S3 storage) and when (one row). The secret access key is stored protected and never read
/// back to the browser: the screen shows only when it was saved.
/// </summary>
public sealed class BackupSettings
{
    public const int KeepBeforeRestoreDays = 90;

    /// <summary>Warsaw time: the IANA name on Linux, the Windows name where the IANA one is unknown (invariant globalization).</summary>
    public static readonly string DefaultTimeZone = TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Warsaw", out _)
        ? "Europe/Warsaw"
        : "Central European Standard Time";

    private BackupSettings() { } // EF Core

    public Guid Id { get; private init; }
    public string Endpoint { get; private set; } = "";
    public string Bucket { get; private set; } = "";
    public string Region { get; private set; } = "";

    /// <summary>A folder in the bucket, empty or ending with "/".</summary>
    public string Prefix { get; private set; } = "";

    public string AccessKeyId { get; private set; } = "";
    public string? ProtectedSecret { get; private set; }
    public DateTimeOffset? SecretSavedAt { get; private set; }

    /// <summary>Path-style addresses (MinIO, RustFS): http://host/bucket/key instead of http://bucket.host/key.</summary>
    public bool PathStyle { get; private set; }

    public bool ScheduleEnabled { get; private set; }
    public TimeOnly DailyAt { get; private set; } = new(2, 0);
    public string TimeZone { get; private set; } = DefaultTimeZone;
    public int KeepDaily { get; private set; } = 30;
    public int KeepMonthly { get; private set; } = 12;
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Enough to talk to the storage.</summary>
    public bool IsConfigured => Endpoint.Length > 0 && Bucket.Length > 0 && AccessKeyId.Length > 0 && ProtectedSecret is not null;

    public static BackupSettings Empty(DateTimeOffset now) => new() { Id = Guid.CreateVersion7(now), UpdatedAt = now };

    /// <summary>Saves the form; a null secret keeps the saved one.</summary>
    public Result<Done> Update(BackupSettingsInput input, string? protectedSecret, DateTimeOffset now)
    {
        var problems = new List<Problem>();
        var endpoint = (input.Endpoint ?? "").Trim().TrimEnd('/');
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            problems.Add(
                new(
                    "backup.endpoint_invalid",
                    "/endpoint",
                    "The endpoint is an http(s) address, e.g. https://s3.eu-central-1.amazonaws.com."
                )
            );
        var bucket = (input.Bucket ?? "").Trim();
        if (bucket.Length is < 3 or > 63 || !bucket.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '-' or '.'))
            problems.Add(new("backup.bucket_invalid", "/bucket", "The bucket name has 3-63 lower-case letters, digits, dots or dashes."));
        var region = (input.Region ?? "").Trim();
        if (region.Length is 0 or > 64)
            problems.Add(
                new("backup.region_required", "/region", "Give the region, e.g. eu-central-1 (us-east-1 for most self-hosted storage).")
            );
        var prefix = (input.Prefix ?? "").Trim().Trim('/');
        if (prefix.Length > 200 || prefix.Contains("//") || prefix.Contains('\\'))
            problems.Add(new("backup.prefix_invalid", "/prefix", "The prefix is a folder like sdd-wiki or backups/wiki."));
        var key = (input.AccessKeyId ?? "").Trim();
        if (key.Length is 0 or > 128)
            problems.Add(new("backup.key_required", "/accessKeyId", "Give the access key ID."));
        if (protectedSecret is null && ProtectedSecret is null)
            problems.Add(new("backup.secret_required", "/secretAccessKey", "Give the secret access key."));
        if (!TimeOnly.TryParseExact(input.DailyAt ?? "", "HH:mm", out var dailyAt))
            problems.Add(new("backup.time_invalid", "/dailyAt", "The time is HH:mm, e.g. 02:00."));
        var zone = string.IsNullOrWhiteSpace(input.TimeZone) ? DefaultTimeZone : input.TimeZone.Trim();
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _))
            problems.Add(new("backup.zone_invalid", "/timeZone", $"Unknown time zone {zone}."));
        if (input.KeepDaily is < 1 or > 3650)
            problems.Add(new("backup.keep_daily_invalid", "/keepDaily", "Keep daily backups for 1 to 3650 days."));
        if (input.KeepMonthly is < 0 or > 600)
            problems.Add(new("backup.keep_monthly_invalid", "/keepMonthly", "Keep monthly backups for 0 to 600 months."));
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        (Endpoint, Bucket, Region, Prefix, AccessKeyId) = (endpoint, bucket, region, prefix.Length == 0 ? "" : prefix + "/", key);
        (PathStyle, ScheduleEnabled, DailyAt, TimeZone) = (input.PathStyle, input.ScheduleEnabled, dailyAt, zone);
        (KeepDaily, KeepMonthly, UpdatedAt) = (input.KeepDaily, input.KeepMonthly, now);
        if (protectedSecret is not null)
            (ProtectedSecret, SecretSavedAt) = (protectedSecret, now);
        return Done.Value;
    }
}
