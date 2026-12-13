namespace SddWiki.Domain.Accounts;

/// <summary>
/// Sign-in through an external OIDC provider (e.g. Microsoft Entra ID), one per instance. Changed by an admin on the
/// "Sign-in" screen and used from the next sign-in, without a restart. The client secret is stored encrypted: the
/// domain only keeps the protected text and when it was saved.
/// </summary>
public sealed class OidcSettings
{
    /// <summary>The only row.</summary>
    public static readonly Guid SingletonId = new("0193d2a0-0000-7000-8000-000000000001");

    public const int DisplayNameMaxLength = 60;
    public const int AuthorityMaxLength = 300;
    public const int ClientIdMaxLength = 200;
    public static readonly IReadOnlyList<string> DefaultScopes = ["openid", "profile", "email"];

    private OidcSettings() { } // EF Core

    public Guid Id { get; private init; }
    public bool Enabled { get; private set; }
    public string DisplayName { get; private set; } = "";
    public string Authority { get; private set; } = "";
    public string ClientId { get; private set; } = "";
    public string? ClientSecretProtected { get; private set; }
    public DateTimeOffset? ClientSecretSavedAt { get; private set; }
    public List<string> Scopes { get; private set; } = [];
    public List<string> AllowedDomains { get; private set; } = [];
    public bool AutoProvision { get; private set; }
    public DateTimeOffset? LastTestedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Before anyone saved settings: disabled, Microsoft wording, accounts created automatically.</summary>
    public static OidcSettings Empty(DateTimeOffset now) =>
        new()
        {
            Id = SingletonId,
            DisplayName = "Sign in with Microsoft",
            Scopes = [.. DefaultScopes],
            AutoProvision = true,
            UpdatedAt = now,
        };

    public bool IsConfigured => Authority.Length > 0 && ClientId.Length > 0 && ClientSecretProtected is not null;

    /// <summary>
    /// Saves what the admin typed. <paramref name="protectedSecret"/> null keeps the secret already saved.
    /// Enabling needs a complete configuration.
    /// </summary>
    public Result<Done> Update(OidcSettingsInput input, string? protectedSecret, DateTimeOffset now)
    {
        var problems = new List<Problem>();
        var displayName = (input.DisplayName ?? "").Trim();
        var authority = (input.Authority ?? "").Trim().TrimEnd('/');
        var clientId = (input.ClientId ?? "").Trim();
        if (displayName.Length is 0 or > DisplayNameMaxLength)
            problems.Add(new Problem("oidc.display_name_invalid", "/displayName", $"Button text: 1-{DisplayNameMaxLength} characters."));
        if (authority.Length > 0 && !IsHttpUrl(authority))
            problems.Add(new Problem("oidc.authority_invalid", "/authority", "Authority must be an http(s) address."));
        if (authority.Length > AuthorityMaxLength)
            problems.Add(new Problem("oidc.authority_invalid", "/authority", $"Authority: at most {AuthorityMaxLength} characters."));
        if (clientId.Length > ClientIdMaxLength)
            problems.Add(new Problem("oidc.client_id_invalid", "/clientId", $"Client id: at most {ClientIdMaxLength} characters."));

        var scopes = Clean(input.Scopes ?? DefaultScopes);
        if (!scopes.Contains("openid"))
            problems.Add(new Problem("oidc.scopes_invalid", "/scopes", "Scopes must include openid."));
        var domains = Clean(input.AllowedDomains).Select(d => d.TrimStart('@').ToLowerInvariant()).Distinct().ToList();

        var secret = protectedSecret ?? ClientSecretProtected;
        if (input.Enabled && (authority.Length == 0 || clientId.Length == 0 || secret is null))
            problems.Add(new Problem("oidc.incomplete", null, "Enter the authority, the client id and the client secret before enabling."));
        if (problems.Count > 0)
            return Fail.Invalid(problems);

        if (authority != Authority)
            LastTestedAt = null;
        Enabled = input.Enabled;
        DisplayName = displayName;
        Authority = authority;
        ClientId = clientId;
        if (protectedSecret is not null)
        {
            ClientSecretProtected = protectedSecret;
            ClientSecretSavedAt = now;
        }
        Scopes = scopes;
        AllowedDomains = domains;
        AutoProvision = input.AutoProvision;
        UpdatedAt = now;
        return Done.Value;
    }

    /// <summary>The discovery document of the authority answered and its issuer matched.</summary>
    public void Tested(DateTimeOffset now) => LastTestedAt = now;

    /// <summary>An empty list lets in everyone the provider signs in; otherwise the e-mail domain or the Entra tenant must be listed.</summary>
    public bool Allows(ExternalLogin login) =>
        AllowedDomains.Count == 0
        || (login.EmailDomain is { } domain && AllowedDomains.Contains(domain))
        || (login.TenantId is { } tenant && AllowedDomains.Contains(tenant.ToLowerInvariant()));

    private static List<string> Clean(IEnumerable<string>? values) =>
        (values ?? []).Select(v => v.Trim()).Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).ToList();

    private static bool IsHttpUrl(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}

/// <summary>The fields of the "Sign-in" screen (the secret goes separately, already encrypted).</summary>
public sealed record OidcSettingsInput(
    bool Enabled,
    string? DisplayName,
    string? Authority,
    string? ClientId,
    IReadOnlyList<string>? Scopes,
    IReadOnlyList<string>? AllowedDomains,
    bool AutoProvision
);
