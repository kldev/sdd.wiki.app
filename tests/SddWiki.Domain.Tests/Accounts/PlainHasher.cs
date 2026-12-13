using SddWiki.Domain.Accounts;

namespace SddWiki.Domain.Tests.Accounts;

/// <summary>Readable "hash" for domain tests: bcrypt itself is tested through the API.</summary>
internal sealed class PlainHasher : IPasswordHasher
{
    public string Hash(string password) => "plain:" + password;

    public bool Verify(string password, string? hash) => hash == "plain:" + password;
}
