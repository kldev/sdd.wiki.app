using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>PUT /api/spaces/{spaceKey} {"name","description","visibility"} - 204 (Admin of the space). The key stays.</summary>
public static class UpdateSpace
{
    public sealed record Request(string? Name, string? Description, SpaceVisibility Visibility);

    public sealed record Command(Guid ActorId, string SpaceKey, Request Space) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Spaces.ByKey, Endpoint).WithName("Update space").WithSummary("Name, description, visibility");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, request), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken) =>
            (await db.SpaceWithRoleAsync(command.SpaceKey, command.ActorId, SpaceRole.Admin, cancellationToken)).Then(access =>
                access.Space.Update(command.Space.Name, command.Space.Description, command.Space.Visibility)
            );
    }
}
