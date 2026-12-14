using System.Text;

namespace SddWiki.Domain.Accounts;

/// <summary>
/// Rules for a password a person chooses (not for generated temporary passwords). The minimum length is set per
/// installation: a wiki that is reachable only in the office network can live with short passwords.
/// </summary>
public sealed class PasswordPolicy
{
    /// <summary>The setting of the Api and the Migrator (env Passwords__MinLength, PASSWORD_MIN_LENGTH in compose).</summary>
    public const string MinLengthSetting = "Passwords:MinLength";

    public const int DefaultMinLength = 6;

    /// <summary>Shorter than this is not a password; the setting is refused at startup.</summary>
    private const int LowestMinLength = 4;

    /// <summary>bcrypt reads only the first 72 bytes: a longer password would silently ignore its end.</summary>
    private const int MaxBytes = 72;

    // the most common passwords; checked whatever the minimum length is
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "123456",
        "1234567",
        "12345678",
        "123456789",
        "1234567890",
        "123456789012",
        "1234567890123",
        "123123",
        "654321",
        "111111",
        "000000",
        "abc123",
        "admin1",
        "admin123",
        "administrator",
        "password",
        "password1",
        "password123",
        "password1234",
        "password12345",
        "passwordpassword",
        "qwerty",
        "qwerty123",
        "qwerty123456",
        "qwertyuiop",
        "qwertyuiop12",
        "111111111111",
        "000000000000",
        "iloveyou",
        "iloveyou1234",
        "letmein",
        "letmein12345",
        "welcome",
        "welcome12345",
    };

    public PasswordPolicy(int minLength = DefaultMinLength)
    {
        if (minLength is < LowestMinLength or > MaxBytes)
            throw new ArgumentOutOfRangeException(
                nameof(minLength),
                minLength,
                $"The minimum password length must be {LowestMinLength}-{MaxBytes}."
            );
        MinLength = minLength;
    }

    public int MinLength { get; }

    /// <summary>Every broken rule at once, with <paramref name="field"/> as the JSON Pointer of the password field.</summary>
    public IReadOnlyList<Problem> Check(string password, string login, string field)
    {
        var problems = new List<Problem>();
        if (password.Length < MinLength)
            problems.Add(new Problem("password.too_short", field, $"Use at least {MinLength} characters."));
        if (Encoding.UTF8.GetByteCount(password) > MaxBytes)
            problems.Add(new Problem("password.too_long", field, $"Use at most {MaxBytes} bytes (about {MaxBytes} letters)."));
        if (string.Equals(password.Trim(), login, StringComparison.OrdinalIgnoreCase))
            problems.Add(new Problem("password.same_as_login", field, "The password must not be your login."));
        if (Common.Contains(password))
            problems.Add(new Problem("password.too_common", field, "This password is one of the most common ones - choose another."));
        return problems;
    }
}
