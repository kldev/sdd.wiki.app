using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;
using SddWiki.Persistence.Specs;

namespace SddWiki.Api.Features.Specs;

/// <summary>POST /api/spaces/{spaceKey}/specs {"title","summary"} - 201: a new spec in Requirements; its creator owns it (Editor).</summary>
public static class CreateSpec
{
    public sealed record Request(string Title, string? Summary);

    public sealed record Command(Guid ActorId, string SpaceKey, string Title, string? Summary) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Specs.Create, Endpoint).WithName("Create spec").WithSummary("A new spec in the space");

    private static async Task<Results<Created<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(me.UserId, spaceKey, request.Title, request.Summary), ct);
        return result.TryGet(out var saved, out var failure)
            ? TypedResults.Created(ApiEndpoints.Specs.Of(spaceKey.ToLowerInvariant(), saved.Key), saved)
            : ProblemResult.From(failure);
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<SpecSaved>>
    {
        public async ValueTask<Result<SpecSaved>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.SpaceWithRoleAsync(command.SpaceKey, command.ActorId, SpaceRole.Editor, cancellationToken);
            if (!found.TryGet(out var access, out var failure))
                return failure;
            var number = await db.NextSpecNumberAsync(access.Space.Id, cancellationToken);
            var created = Spec.Create(
                access.Space.Id,
                number,
                command.Title,
                command.Summary,
                command.ActorId,
                clock.GetUtcNow(),
                ChangeOrigin.Current
            );
            if (!created.TryGet(out var spec, out failure))
                return failure;
            db.Specs.Add(spec);
            audit.Record(command.ActorId, AuditKind.Spec, $"spec {access.Space.Key}/{spec.Key}", $"created \"{spec.Title}\"");
            return new SpecSaved(spec.Key, null, spec.Revision);
        }
    }
}
