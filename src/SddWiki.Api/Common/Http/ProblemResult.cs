using System.Reflection;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.Options;
using SddWiki.Domain;

namespace SddWiki.Api.Common.Http;

/// <summary>application/problem+json body: one shape for every refusal, with a stable code per problem for the front.</summary>
public sealed record ProblemBody(string Type, string Title, int Status, IReadOnlyList<Problem> Problems);

/// <summary>A refusal as an HTTP result: a domain <see cref="Failure"/> (400 / 403 / 404 / 409) or a sign-in answer (401 / 403).</summary>
public sealed class ProblemResult(int status, string title, IReadOnlyList<Problem> problems)
    : IResult,
        IStatusCodeHttpResult,
        IEndpointMetadataProvider
{
    public const string ContentType = "application/problem+json";

    public int? StatusCode => status;

    public IReadOnlyList<Problem> Problems => problems;

    public static ProblemResult From(Failure failure) =>
        failure switch
        {
            InvalidData => new ProblemResult(StatusCodes.Status400BadRequest, "Invalid data", failure.Problems),
            SddWiki.Domain.Forbidden => new ProblemResult(StatusCodes.Status403Forbidden, "Not allowed", failure.Problems),
            // qualified: the global using of HttpResults also brings NotFound and Conflict
            // ReSharper disable RedundantNameQualifier
            SddWiki.Domain.NotFound => new ProblemResult(StatusCodes.Status404NotFound, "Not found", failure.Problems),
            SddWiki.Domain.Conflict => new ProblemResult(StatusCodes.Status409Conflict, "Not allowed in this state", failure.Problems),
            // ReSharper restore RedundantNameQualifier
        };

    public static ProblemResult Unauthorized(Problem problem) => new(StatusCodes.Status401Unauthorized, "Sign-in required", [problem]);

    public static ProblemResult Forbidden(Problem problem) => new(StatusCodes.Status403Forbidden, "Not allowed", [problem]);

    public Task ExecuteAsync(HttpContext httpContext)
    {
        var json = httpContext.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        httpContext.Response.StatusCode = status;
        return httpContext.Response.WriteAsJsonAsync(
            new ProblemBody("about:blank", title, status, problems),
            json,
            ContentType,
            httpContext.RequestAborted
        );
    }

    public static void PopulateMetadata(MethodInfo method, EndpointBuilder builder)
    {
        foreach (var code in new[] { 400, 401, 403, 404, 409 })
            builder.Metadata.Add(new ProducesResponseTypeMetadata(code, typeof(ProblemBody), [ContentType]));
    }
}

/// <summary>Turns a domain result into the endpoint's typed HTTP result.</summary>
public static class ResultHttp
{
    extension<T>(Result<T> result)
        where T : notnull
    {
        public Results<Ok<T>, ProblemResult> ToOk() =>
            result.TryGet(out var value, out var failure) ? TypedResults.Ok(value) : ProblemResult.From(failure);
    }

    extension(Result<Done> result)
    {
        public Results<NoContent, ProblemResult> ToNoContent() =>
            result.TryGet(out _, out var failure) ? TypedResults.NoContent() : ProblemResult.From(failure);
    }
}
