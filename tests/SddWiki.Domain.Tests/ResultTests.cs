namespace SddWiki.Domain.Tests;

public sealed class ResultTests
{
    private static readonly Problem Stale = new("page.version_conflict", null, "Someone saved a newer version.");

    private static Result<int> Parse(string text) =>
        int.TryParse(text, out var value) ? value : Fail.Invalid(new Problem("number.invalid", "/text", "Not a number."));

    [Fact]
    public void A_value_and_a_failure_both_convert_to_a_result()
    {
        Result<int> ok = 7;
        Result<int> failed = Fail.Conflict(Stale);

        Assert.True(ok.TryGet(out var value, out _));
        Assert.Equal(7, value);
        Assert.False(failed.TryGet(out _, out var failure));
        Assert.True(failure is { Value: Conflict });
    }

    [Fact]
    public void Then_runs_the_next_step_only_after_a_success()
    {
        var doubled = Parse("21").Then(n => (Result<int>)(n * 2));
        var stopped = Parse("x").Then(n => (Result<int>)(n * 2));

        Assert.True(doubled.TryGet(out var value, out _));
        Assert.Equal(42, value);
        Assert.False(stopped.TryGet(out _, out var failure));
        Assert.Equal("number.invalid", failure.Problems.Single().Code);
    }

    [Fact]
    public void Every_failure_case_lists_its_problems()
    {
        Failure[] failures = [Fail.Invalid(Stale, Stale), Fail.NotFound(Stale), Fail.Forbidden(Stale), Fail.Conflict(Stale)];

        Assert.Equal([2, 1, 1, 1], failures.Select(f => f.Problems.Count));
    }
}
