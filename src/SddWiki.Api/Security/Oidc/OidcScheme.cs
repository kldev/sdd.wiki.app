namespace SddWiki.Api.Security.Oidc;

/// <summary>The external sign-in scheme: one provider per instance, configured in the database (wiki.oidc_settings).</summary>
public static class OidcScheme
{
    public const string Name = "oidc";

    /// <summary>The address the provider sends the person back to; the admin pastes {host}/signin-oidc into the provider.</summary>
    public const string CallbackPath = "/signin-oidc";

    /// <summary>Where the browser lands after a refused external sign-in; the SPA shows the reason from ?error=.</summary>
    public const string SignInPage = "/sign-in";
}
