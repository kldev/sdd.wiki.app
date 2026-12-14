using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>
/// POST /api/spaces {"key","name","description","visibility"} - 201 (instance Admin or Owner). The person creating it
/// becomes its first Admin. The key never changes afterwards.
/// </summary>
public static class CreateSpace
{
    public sealed record Request(string? Key, string? Name, string? Description, SpaceVisibility? Visibility);

    public sealed record Command(Guid CreatorId, Request Space) : ICommand<Result<string>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Spaces.Create, Endpoint)
            .RequireAuthorization(WikiPolicies.Admin)
            .WithName("Create space")
            .WithSummary("New space");

    private static async Task<Results<Created<SpaceDetail>, ProblemResult>> Endpoint(
        Request request,
        CurrentUser me,
        ISender sender,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(me.UserId, request), ct);
        if (!result.TryGet(out var key, out var failure))
            return ProblemResult.From(failure);
        var (space, _) = await db.SpaceForAsync(key, me.UserId, ct);
        return TypedResults.Created(ApiEndpoints.Spaces.Of(key), await db.SpaceDetailAsync(space!, SpaceRole.Admin, ct));
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<string>>
    {
        public async ValueTask<Result<string>> Handle(Command command, CancellationToken cancellationToken)
        {
            var request = command.Space;
            var created = Space.Create(
                request.Key,
                request.Name,
                request.Description,
                request.Visibility ?? SpaceVisibility.Members,
                command.CreatorId,
                clock.GetUtcNow()
            );
            if (!created.TryGet(out var space, out var failure))
                return failure;
            if (await db.Spaces.AnyAsync(s => s.Key == space.Key, cancellationToken))
                return Fail.Conflict(new Problem("space.key_taken", "/key", $"The key {space.Key} is already used."));

            db.Spaces.Add(space);
            audit.Record(
                command.CreatorId,
                AuditKind.Space,
                $"space {space.Key}",
                $"created \"{space.Name}\", visible to {space.Visibility}"
            );
            await db.SaveChangesAsync(cancellationToken);
            return space.Key;
        }
    }
}
