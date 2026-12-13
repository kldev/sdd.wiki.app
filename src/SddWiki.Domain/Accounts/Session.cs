namespace SddWiki.Domain.Accounts;

/// <summary>
/// One signed-in device (aggregate root). The cookie carries only the session id; every request checks that the
/// session is still active, so ending it from "My account" or disabling the account signs the device out at once.
/// </summary>
public sealed class Session
{
    /// <summary>"Keep me signed in".</summary>
    public static readonly TimeSpan PersistentLifetime = TimeSpan.FromDays(30);

    /// <summary>Without "Keep me signed in": the cookie ends with the browser, the session after 12 hours at the latest.</summary>
    public static readonly TimeSpan BrowserLifetime = TimeSpan.FromHours(12);

    /// <summary>LastSeenAt is written at most this often, not on every request.</summary>
    public static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(5);

    public const int DeviceMaxLength = 200;

    private Session() { } // EF Core

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public SignInMethod Method { get; private set; }
    public bool Persistent { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public string Device { get; private set; } = "";
    public string IpAddress { get; private set; } = "";
    public DateTimeOffset? EndedAt { get; private set; }

    public static Session Start(Guid userId, SignInMethod method, bool persistent, string? device, string? ipAddress, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            Method = method,
            Persistent = persistent,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + (persistent ? PersistentLifetime : BrowserLifetime),
            Device = Shorten(device),
            IpAddress = ipAddress ?? "",
        };

    public bool IsActive(DateTimeOffset now) => EndedAt is null && ExpiresAt > now;

    /// <summary>Records activity; true when something changed and needs saving.</summary>
    public bool Touch(DateTimeOffset now)
    {
        if (now - LastSeenAt < TouchInterval)
            return false;
        LastSeenAt = now;
        return true;
    }

    public void End(DateTimeOffset now) => EndedAt ??= now;

    private static string Shorten(string? device)
    {
        var text = (device ?? "").Trim();
        return text.Length <= DeviceMaxLength ? text : text[..DeviceMaxLength];
    }
}
