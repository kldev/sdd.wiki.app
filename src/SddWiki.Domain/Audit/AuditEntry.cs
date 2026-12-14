namespace SddWiki.Domain.Audit;

/// <summary>What an audit entry records; the audit screen groups them into security, content and backups.</summary>
public enum AuditKind
{
    /// <summary>A successful sign-in (password or an identity provider).</summary>
    SignIn,

    /// <summary>A refused sign-in: wrong login or password, a disabled or locked account, an expired password.</summary>
    SignInFailed,

    /// <summary>An account was locked after too many wrong passwords.</summary>
    AccountLocked,

    /// <summary>An account was created, changed, disabled, enabled, unlocked; a password or an access token changed.</summary>
    Account,

    /// <summary>Who may do what: an instance role, a space membership or role, ownership.</summary>
    Permission,

    /// <summary>A space was created, renamed, archived, restored or deleted.</summary>
    Space,

    /// <summary>A page or folder was created, saved, moved, deleted or restored to an earlier version.</summary>
    Edit,

    /// <summary>Files were uploaded into a space.</summary>
    Upload,

    /// <summary>A page, folder or space was downloaded, a spec exported.</summary>
    Download,

    /// <summary>A spec was created or deleted, its owner or phase changed, an approval asked for or decided.</summary>
    Spec,

    /// <summary>Instance settings, e.g. the sign-in providers.</summary>
    Settings,

    /// <summary>A backup ran (by schedule or by hand).</summary>
    Backup,

    /// <summary>Data was restored from a backup.</summary>
    Restore,
}

public enum AuditResult
{
    Success,
    Refused,
}

/// <summary>Where the action came from.</summary>
public enum AuditVia
{
    /// <summary>The app in the browser (or the API with a session cookie).</summary>
    Web,

    /// <summary>An agent through the MCP server, acting in the name of the token's owner.</summary>
    Mcp,

    /// <summary>The system itself: the Migrator, a scheduled job.</summary>
    System,
}

/// <summary>
/// One line of the audit log: who did what, to what, from where and whether it went through. Written in the same
/// transaction as the change it records, never changed or deleted by the application (retention is a separate job).
/// No passwords, tokens or other secrets in the text.
/// </summary>
public sealed class AuditEntry
{
    public const int TargetMaxLength = 500;
    public const int DetailsMaxLength = 2000;
    public const int LoginMaxLength = 100;
    public const int AddressMaxLength = 64;

    private AuditEntry() { } // EF Core

    public Guid Id { get; private init; }
    public DateTimeOffset At { get; private init; }

    /// <summary>The person; null for the system and for a sign-in with a login that does not exist.</summary>
    public Guid? UserId { get; private init; }

    /// <summary>The login typed on the sign-in page, kept only for a refused sign-in.</summary>
    public string? Login { get; private init; }

    public AuditKind Kind { get; private init; }

    /// <summary>What it is about, readable: "it/kubernetes/helm.md v3 → v4", "user tsilva".</summary>
    public string Target { get; private init; } = "";

    public AuditResult Result { get; private init; }

    /// <summary>More about it: a role before and after, the number of files, a reason for a refusal.</summary>
    public string? Details { get; private init; }

    public string? IpAddress { get; private init; }
    public AuditVia Via { get; private init; }

    public static AuditEntry Create(
        AuditKind kind,
        string target,
        Guid? userId,
        DateTimeOffset at,
        AuditVia via = AuditVia.Web,
        AuditResult result = AuditResult.Success,
        string? details = null,
        string? ipAddress = null,
        string? login = null
    ) =>
        new()
        {
            Id = Guid.CreateVersion7(at),
            At = at,
            UserId = userId,
            Login = Cut(login, LoginMaxLength),
            Kind = kind,
            Target = Cut(target, TargetMaxLength) ?? "",
            Result = result,
            Details = Cut(details, DetailsMaxLength),
            IpAddress = Cut(ipAddress, AddressMaxLength),
            Via = via,
        };

    private static string? Cut(string? text, int max) =>
        string.IsNullOrWhiteSpace(text) ? null
        : text.Trim().Length <= max ? text.Trim()
        : text.Trim()[..(max - 1)] + "…";
}
