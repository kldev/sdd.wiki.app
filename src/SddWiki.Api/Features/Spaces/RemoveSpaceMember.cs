using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>DELETE /api/spaces/{spaceKey}/members/{userId} - 204 (Admin of the space). Never the last Admin.</summary>
public static class RemoveSpaceMember
{
    public sealed record Command(Guid ActorId, string SpaceKey, Guid UserId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete(ApiEndpoints.Spaces.MemberById, Endpoint)
            .WithName("Remove space member")
            .WithSummary("Take the person out of the space");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        Guid userId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, userId), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken) =>
            (await db.SpaceWithRoleAsync(command.SpaceKey, command.ActorId, SpaceRole.Admin, cancellationToken)).Then(access =>
                access.Space.RemoveMember(command.UserId)
            );
    }
}
