using System.Security.Cryptography;
using System.Text;

namespace SddWiki.Domain.Accounts;

/// <summary>
/// A token a person creates in "My account" for an agent (Claude through MCP) to act in their name and with their rights
/// (aggregate root). Only its SHA-256 hash is stored: the token itself is shown once, when it is created. Disabling the
/// account, revoking the token or its expiry stops it at once.
/// </summary>
public sealed class PersonalAccessToken
{
    /// <summary>Every token starts with this, so a leaked one is easy to recognise (and to search for in a repository).</summary>
    public const string Prefix = "sddw_";

    public const int NameMaxLength = 100;
    public const int MaxLifetimeDays = 365;

    /// <summary>LastUsedAt is written at most this often, not on every call.</summary>
    public static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(5);

    private PersonalAccessToken() { } // EF Core

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = "";

    /// <summary>The start of the token (sddw_AbCd…), to tell tokens apart in the list.</summary>
    public string Hint { get; private set; } = "";
    public string Hash { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? LastUsedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>A new token; the answer carries the token text, which is never stored and cannot be shown again.</summary>
    public static Result<(PersonalAccessToken Token, string Secret)> Create(
        Guid userId,
        string? name,
        int? lifetimeDays,
        DateTimeOffset now
    )
    {
        var problems = new List<Problem>();
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
            problems.Add(new Problem("token.name_required", "/name", "Give the token a name, e.g. the computer or the agent it is for."));
        else if (trimmed.Length > NameMaxLength)
            problems.Add(new Problem("token.name_too_long", "/name", $"The name may have at most {NameMaxLength} characters."));
        if (lifetimeDays is < 1 or > MaxLifetimeDays)
            problems.Add(
                new Problem(
                    "token.lifetime_invalid",
                    "/lifetimeDays",
                    $"A token lasts from 1 to {MaxLifetimeDays} days, or until it is revoked."
                )
            );
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        var secret = Prefix + Base64Url(RandomNumberGenerator.GetBytes(32));
        var token = new PersonalAccessToken
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            Name = trimmed,
            Hint = secret[..(Prefix.Length + 4)],
            Hash = HashOf(secret),
            CreatedAt = now,
            ExpiresAt = lifetimeDays is { } days ? now.AddDays(days) : null,
        };
        return (token, secret);
    }

    /// <summary>The stored form of a token text: hex SHA-256 (a random 256-bit secret needs no slow hash).</summary>
    public static string HashOf(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary>Looks like one of ours: worth a database lookup.</summary>
    public static bool LooksLikeToken(string? text) => text is { Length: > 20 } && text.StartsWith(Prefix, StringComparison.Ordinal);

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && (ExpiresAt is null || ExpiresAt > now);

    /// <summary>Records a call; true when something changed and needs saving.</summary>
    public bool Touch(DateTimeOffset now)
    {
        if (LastUsedAt is { } last && now - last < TouchInterval)
            return false;
        LastUsedAt = now;
        return true;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
