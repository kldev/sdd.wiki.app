namespace SddWiki.Api.Security;

/// <summary>
/// The default policy (plain RequireAuthorization()) needs a signed-in person who has set an own password.
/// <see cref="SignedIn"/> lets in also someone still on a temporary password: only "who am I", "set first password"
/// and "sign out" use it.
/// </summary>
public static class WikiPolicies
{
    public const string SignedIn = "signed-in";

    /// <summary>Owner or Admin (and an own password set): managing accounts, sign-in settings, backups.</summary>
    public const string Admin = "admin";

    /// <summary>An agent with a personal access token (Bearer): the MCP endpoint.</summary>
    public const string Agent = "agent";
}
