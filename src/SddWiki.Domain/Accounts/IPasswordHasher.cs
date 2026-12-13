namespace SddWiki.Domain.Accounts;

/// <summary>One-way password hashing. The implementation (bcrypt) lives outside the domain.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// True when the password matches the hash. A null hash (unknown login, account without a password) is checked
    /// against a dummy hash and returns false, so the answer takes the same time and does not tell whether the login exists.
    /// </summary>
    bool Verify(string password, string? hash);
}
