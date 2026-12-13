using System.Text.RegularExpressions;

namespace SddWiki.Domain.Accounts;

/// <summary>Shape rules for the account fields: login, full name, e-mail.</summary>
public static partial class AccountRules
{
    private const int LoginMinLength = 3;
    public const int LoginMaxLength = 32;
    public const int FullNameMaxLength = 100;
    public const int EmailMaxLength = 254;

    /// <summary>Lower-case letters, digits, dot and dash; starts and ends with a letter or digit.</summary>
    [GeneratedRegex("^[a-z0-9](?:[a-z0-9.-]*[a-z0-9])?$")]
    private static partial Regex LoginPattern();

    /// <summary>Logins are compared without case: stored trimmed and lower-case.</summary>
    public static string NormalizeLogin(string? login) => (login ?? "").Trim().ToLowerInvariant();

    /// <summary>
    /// Login for an account created by an OIDC sign-in: the part of the e-mail before "@", cut to the login rules
    /// ("Jonas.Weber+wiki@acme.example" → "jonas.weber-wiki"). The caller adds -2, -3... when it is taken.
    /// </summary>
    public static string LoginFromEmail(string email)
    {
        var local = email.Split('@')[0].ToLowerInvariant();
        var chars = local.Select(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '-' ? c : '-').ToArray();
        var login = new string(chars).Trim('.', '-');
        if (login.Length > LoginMaxLength - 4)
            login = login[..(LoginMaxLength - 4)].Trim('.', '-');
        return login.Length >= LoginMinLength ? login : "user" + login;
    }

    public static Problem? CheckLogin(string login) =>
        login.Length is < LoginMinLength or > LoginMaxLength || !LoginPattern().IsMatch(login)
            ? new Problem(
                "account.login_invalid",
                "/login",
                $"Login: {LoginMinLength}-{LoginMaxLength} characters, lower-case letters, digits, dot and dash."
            )
            : null;

    public static Problem? CheckFullName(string fullName) =>
        fullName.Length is 0 or > FullNameMaxLength
            ? new Problem("account.full_name_invalid", "/fullName", $"Full name: 1-{FullNameMaxLength} characters.")
            : null;

    public static Problem? CheckEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        var valid =
            email.Length <= EmailMaxLength && at > 0 && at == email.LastIndexOf('@') && at < email.Length - 1 && !email.Contains(' ');
        return valid ? null : new Problem("account.email_invalid", "/email", "Enter an e-mail address like name@example.com.");
    }
}
