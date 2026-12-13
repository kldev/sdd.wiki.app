using System.Diagnostics.CodeAnalysis;

namespace SddWiki.Domain;

/// <summary>One error: a code stable for the frontend, the field it is about (JSON Pointer, e.g. "/title") or null, and a message for people (English).</summary>
public sealed record Problem(string Code, string? Field, string Detail);

/// <summary>Invalid input, all problems at once → 400.</summary>
public sealed record InvalidData(IReadOnlyList<Problem> Problems);

/// <summary>Missing object → 404.</summary>
public sealed record NotFound(Problem Problem);

/// <summary>Operation not allowed in the current state (e.g. a stale page version) → 409.</summary>
public sealed record Conflict(Problem Problem);

/// <summary>The user sees the object but may not do this with it (e.g. a Reader saving a page) → 403.</summary>
public sealed record Forbidden(Problem Problem);

/// <summary>
/// An expected business failure - returned, never thrown. The API maps each case to its status code and
/// application/problem+json with <see cref="Problems"/>; a switch over the cases must handle all of them.
/// </summary>
public union Failure(InvalidData, NotFound, Forbidden, Conflict)
{
    public IReadOnlyList<Problem> Problems =>
        this switch
        {
            InvalidData invalid => invalid.Problems,
            NotFound notFound => [notFound.Problem],
            Forbidden forbidden => [forbidden.Problem],
            Conflict conflict => [conflict.Problem],
        };
}

/// <summary>Factories returning <see cref="Failure"/>, so a method returning <see cref="Result{T}"/> can just <c>return Fail.Conflict(...)</c>.</summary>
public static class Fail
{
    public static Failure Invalid(params IReadOnlyList<Problem> problems) => new InvalidData(problems);

    public static Failure NotFound(Problem problem) => new NotFound(problem);

    public static Failure Conflict(Problem problem) => new Conflict(problem);

    public static Failure Forbidden(Problem problem) => new Forbidden(problem);
}

/// <summary>The value of an operation that succeeds without producing anything (a check, a state change).</summary>
public sealed record Done
{
    public static readonly Done Value = new();

    private Done() { }
}

/// <summary>Lets generic code (e.g. a transaction around a handler) tell a failure from a success without knowing the value type.</summary>
public interface IOutcome
{
    bool IsFailure { get; }
}

/// <summary>Result of a business operation: the value or a <see cref="Failure"/>. Both convert implicitly, so <c>return value;</c> and <c>return Fail.Conflict(...);</c> both work.</summary>
public union Result<T>(T, Failure) : IOutcome
    where T : notnull
{
    public bool IsFailure => Value is Failure;

    /// <summary>Splits the result for imperative code: <c>if (!result.TryGet(out var value, out var failure)) return failure;</c></summary>
    public bool TryGet([MaybeNullWhen(false)] out T value, out Failure failure)
    {
        if (Value is T ok)
        {
            value = ok;
            failure = default;
            return true;
        }
        value = default;
        failure = (Failure)Value!;
        return false;
    }

    /// <summary>Runs <paramref name="next"/> on success; a failure passes through unchanged.</summary>
    public Result<TOut> Then<TOut>(Func<T, Result<TOut>> next)
        where TOut : notnull =>
        this switch
        {
            T value => next(value),
            Failure failure => failure,
        };

    /// <summary>Maps the value on success; a failure passes through unchanged.</summary>
    public Result<TOut> Map<TOut>(Func<T, TOut> map)
        where TOut : notnull =>
        this switch
        {
            T value => map(value),
            Failure failure => failure,
        };
}
