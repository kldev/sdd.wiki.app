using Xunit.Sdk;

namespace SddWiki.Domain.Tests;

/// <summary>Assertions on <see cref="Result{T}"/>: <c>result.Ok()</c> for the value, <c>result.Failure().Is&lt;Conflict&gt;()</c> for a refusal.</summary>
internal static class ResultAssertions
{
    extension<T>(Result<T> result)
        where T : notnull
    {
        public T Ok() =>
            result switch
            {
                T value => value,
                Failure failure => throw FailException.ForFailure(
                    $"Expected success, got {failure.Value?.GetType().Name}: {string.Join("; ", failure.Problems.Select(p => p.Detail))}"
                ),
            };

        public Failure Failure() =>
            result switch
            {
                T value => throw FailException.ForFailure($"Expected a failure, got success: {value}"),
                Failure failure => failure,
            };
    }

    extension(Failure failure)
    {
        /// <summary>Asserts the failure's case (InvalidData, NotFound, Forbidden, Conflict) and returns the failure for its problems.</summary>
        public Failure Is<TCase>()
        {
            Assert.IsType<TCase>(failure.Value);
            return failure;
        }
    }
}
