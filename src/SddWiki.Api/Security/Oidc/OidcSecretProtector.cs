using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace SddWiki.Api.Security.Oidc;

/// <summary>
/// Encrypts the provider's client secret before it goes to the database, with the same Data Protection keys as the
/// cookie. Lost keys = the secret cannot be read any more and the admin enters it again.
/// </summary>
public sealed class OidcSecretProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("SddWiki.OidcClientSecret");

    public string Protect(string secret) => _protector.Protect(secret);

    public string? Unprotect(string? protectedSecret)
    {
        if (protectedSecret is null)
            return null;
        try
        {
            return _protector.Unprotect(protectedSecret);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
