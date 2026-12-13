using System.Text.RegularExpressions;

namespace SddWiki.Domain.Content;

/// <summary>
/// What a person typed into search, as a PostgreSQL text-search query: every word must match, each as a prefix
/// ("cour rout" finds "courier route"). Only letters and digits are kept, so nothing typed can break the query syntax.
/// </summary>
public static partial class SearchQuery
{
    private const int MinLength = 2;
    private const int MaxWords = 8;

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordPattern();

    public static Result<string> Parse(string? text)
    {
        var words = WordPattern().Matches(text ?? "").Select(m => m.Value.ToLowerInvariant()).Distinct().Take(MaxWords).ToList();
        if (words.Sum(w => w.Length) < MinLength)
            return Fail.Invalid(new Problem("search.query_too_short", "/q", $"Type at least {MinLength} letters or digits."));
        return string.Join(" & ", words.Select(w => w + ":*"));
    }
}
