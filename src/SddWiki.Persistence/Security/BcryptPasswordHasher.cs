using SddWiki.Domain.Accounts;

namespace SddWiki.Persistence.Security;

/// <summary>bcrypt with work factor 12 (BCrypt.Net-Next). Shared by the Api and the Migrator (owner's temporary password).</summary>
public sealed class BcryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 12;

    // checked when there is no real hash, so an unknown login costs the same time as a wrong password
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("no account has this password", WorkFactor);

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string? hash)
    {
        if (hash is null)
        {
            BCrypt.Net.BCrypt.Verify(password, DummyHash);
            return false;
        }
        return BCrypt.Net.BCrypt.Verify(password, hash);
    }
}
