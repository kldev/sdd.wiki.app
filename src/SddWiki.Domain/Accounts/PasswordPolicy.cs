using System.Text;

namespace SddWiki.Domain.Accounts;

/// <summary>Rules for a password a person chooses (not for generated temporary passwords).</summary>
public static class PasswordPolicy
{
    private const int MinLength = 12;

    /// <summary>bcrypt reads only the first 72 bytes: a longer password would silently ignore its end.</summary>
    private const int MaxBytes = 72;

    // the most common passwords that pass the length rule; a longer list can come from a file later
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "123456789012",
        "1234567890123",
        "password1234",
        "password12345",
        "passwordpassword",
        "qwertyuiop12",
        "qwerty123456",
        "111111111111",
        "000000000000",
        "iloveyou1234",
        "letmein12345",
        "administrator",
        "welcome12345",
    };

    /// <summary>Every broken rule at once, with <paramref name="field"/> as the JSON Pointer of the password field.</summary>
    public static IReadOnlyList<Problem> Check(string password, string login, string field)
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
