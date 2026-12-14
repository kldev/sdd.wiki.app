using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>DELETE …/specs/{specKey} - 204: the spec with everything in it; its number is not given again (Admin of the space).</summary>
public static class DeleteSpec
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapDelete(ApiEndpoints.Specs.ByKey, Endpoint).WithName("Delete spec").WithSummary("Delete the spec");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.SpecWithRightAsync(
                command.SpaceKey,
                command.SpecKey,
                command.ActorId,
                SpecRight.Delete,
                cancellationToken
            );
            if (!found.TryGet(out var access, out var failure))
                return failure;
            db.Specs.Remove(access.Spec);
            audit.Record(
                command.ActorId,
                AuditKind.Spec,
                $"spec {access.Space.Key}/{access.Spec.Key}",
                $"deleted \"{access.Spec.Title}\" in {access.Spec.Phase}"
            );
            return Done.Value;
        }
    }
}
