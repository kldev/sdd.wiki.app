namespace SddWiki.Domain.Accounts;

/// <summary>The identity is pinned to this account: sign it in (its status decides).</summary>
public sealed record UseAccount(User Account);

/// <summary>A local account has the same e-mail: an admin must link it first.</summary>
public sealed record WaitForLink(User Account);

/// <summary>Nobody has this identity or e-mail, and accounts may be created: create one.</summary>
public sealed record CreateAccount;

/// <summary>Not let in, with the reason the sign-in page shows.</summary>
public sealed record Refuse(Problem Problem);

public union ExternalSignInDecision(UseAccount, WaitForLink, CreateAccount, Refuse);

/// <summary>
/// What to do with a person the OIDC provider has just signed in. Permissions never come from the provider's claims:
/// a new account is a Member and an admin decides the rest.
/// </summary>
public static class ExternalSignIn
{
    public static ExternalSignInDecision Decide(OidcSettings settings, ExternalLogin login, User? pinnedTo, User? sameEmail)
    {
        if (!settings.Enabled)
            return new Refuse(new Problem("auth.oidc_disabled", null, "Signing in with an external provider is turned off."));
        if (pinnedTo is not null)
            return new UseAccount(pinnedTo);
        if (!settings.Allows(login))
            return new Refuse(
                new Problem("auth.oidc_not_allowed", null, "Your organization is not allowed to sign in here. Ask an admin for an account.")
            );
        if (login.Email is null || AccountRules.CheckEmail(login.Email) is not null)
            return new Refuse(new Problem("auth.oidc_email_missing", null, "The provider did not share your e-mail address."));
        // never pinned on its own: whoever controls the provider could set this address and take the account over
        if (sameEmail is not null)
            return new WaitForLink(sameEmail);
        if (!settings.AutoProvision)
            return new Refuse(new Problem("auth.oidc_no_account", null, "You have no account here yet. Ask an admin to create one."));
        return new CreateAccount();
    }
}
