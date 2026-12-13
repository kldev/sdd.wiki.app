using System.Security.Cryptography;

namespace SddWiki.Domain.Accounts;

/// <summary>One-time password an admin hands over: shown once, valid 72 hours, must be changed at the first sign-in.</summary>
public static class TemporaryPassword
{
    // no 0/O, 1/l/I: easy to read aloud and type
    private const string Alphabet = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>Four groups of four characters, e.g. "Rv7k-q2Lm-9Tzb-Hn4p" - 16 characters from 55 symbols, about 92 bits.</summary>
    public static string Generate() => string.Join('-', Enumerable.Range(0, 4).Select(_ => RandomNumberGenerator.GetString(Alphabet, 4)));
}
