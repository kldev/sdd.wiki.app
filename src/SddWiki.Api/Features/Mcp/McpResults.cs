using Microsoft.AspNetCore.Http.HttpResults;
using ModelContextProtocol;
using SddWiki.Api.Common.Http;
using SddWiki.Domain;

namespace SddWiki.Api.Features.Mcp;

/// <summary>
/// The tools call the same endpoints and commands as the screen; a refusal becomes a tool error whose text carries the
/// server's codes and sentences (e.g. "spec.stale (/revision): …"), so the agent can react to them.
/// </summary>
internal static class McpResults
{
    public static T Value<T>(Results<Ok<T>, ProblemResult> answer) =>
        answer.Result switch
        {
            Ok<T> { Value: { } value } => value,
            ProblemResult problem => throw Refused(problem.Problems),
            _ => throw new McpException("The server gave no answer."),
        };

    public static T Value<T>(Result<T> result)
        where T : notnull => result.TryGet(out var value, out var failure) ? value : throw Refused(failure.Problems);

    public static McpException Refused(IEnumerable<Problem> problems) =>
        new(string.Join("\n", problems.Select(p => p.Field is { } at ? $"{p.Code} ({at}): {p.Detail}" : $"{p.Code}: {p.Detail}")));
}
