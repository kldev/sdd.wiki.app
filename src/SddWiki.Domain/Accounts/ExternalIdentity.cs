namespace SddWiki.Domain.Accounts;

/// <summary>
/// A person's identity at an OIDC provider, pinned to an account (part of the <see cref="User"/> aggregate).
/// Issuer + subject point at exactly one account; one account has at most one identity per issuer.
/// </summary>
public sealed class ExternalIdentity
{
    public const int IssuerMaxLength = 300;
    public const int SubjectMaxLength = 200;

    private ExternalIdentity() { } // EF Core

    public Guid Id { get; private init; }
    public Guid UserId { get; private init; }
    public string Issuer { get; private init; } = "";
    public string Subject { get; private init; } = "";
    public string? EmailFromToken { get; private set; }
    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset LastUsedAt { get; private set; }

    internal static ExternalIdentity Create(Guid userId, ExternalLogin login, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            Issuer = login.Issuer,
            Subject = login.Subject,
            EmailFromToken = login.Email,
            CreatedAt = now,
            LastUsedAt = now,
        };

    internal void Used(string? email, DateTimeOffset now)
    {
        EmailFromToken = email;
        LastUsedAt = now;
    }
}

/// <summary>
/// What the provider says about the person after a successful sign-in there. Subject is the stable id
/// (for Microsoft Entra the "oid" claim); TenantId is Entra's "tid", null for other providers.
/// </summary>
public sealed record ExternalLogin(string Issuer, string Subject, string? Email, string? FullName, string? TenantId)
{
    /// <summary>The part after "@", lower-case; null without a usable e-mail.</summary>
    public string? EmailDomain =>
        Email is { } email && email.LastIndexOf('@') is var at and > 0 && at < email.Length - 1
            ? email[(at + 1)..].ToLowerInvariant()
            : null;
}
