using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>POST /api/auth/sign-out - ends this device's session and drops the cookie; 204.</summary>
public static class SignOut
{
    public sealed record Command(Guid SessionId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Auth.SignOut, Endpoint)
            .RequireAuthorization(WikiPolicies.SignedIn)
            .WithName("Sign out")
            .WithSummary("Sign out of this device");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        HttpContext http,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(me.SessionId), ct);
        await SessionCookie.SignOutAsync(http);
        return result.ToNoContent();
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var session = await db.Sessions.FindAsync([command.SessionId], cancellationToken);
            session?.End(clock.GetUtcNow());
            return Done.Value;
        }
    }
}
