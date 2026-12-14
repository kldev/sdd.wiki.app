using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>PUT /api/users/{userId} {"fullName","email"} - 200 with the account. The login never changes.</summary>
public static class UpdateUser
{
    public sealed record Request(string? FullName, string? Email);

    public sealed record Command(Guid ActorId, Guid UserId, string? FullName, string? Email) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Users.ById, Endpoint).WithName("Update user").WithSummary("Change name and e-mail");

    private static async Task<Results<Ok<UserItem>, ProblemResult>> Endpoint(
        Guid userId,
        Request? request,
        CurrentUser me,
        ISender sender,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(me.UserId, userId, request?.FullName, request?.Email), ct);
        return result.TryGet(out _, out var failure) ? TypedResults.Ok((await db.UserItemAsync(userId, ct))!) : ProblemResult.From(failure);
    }

    public sealed class Handler(WikiDbContext db, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken) =>
            (await db.ActorAndTargetAsync(command.ActorId, command.UserId, cancellationToken)).Then(pair =>
                UserAdministration
                    .CheckManages(pair.Actor, pair.Target)
                    .Then(_ => pair.Target.UpdateDetails(command.FullName, command.Email))
                    .Map(done =>
                    {
                        audit.Record(command.ActorId, AuditKind.Account, $"user {pair.Target.Login}", "name or e-mail changed");
                        return done;
                    })
            );
    }
}
