using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>
/// POST …/specs/{specKey}/phase {"revision","phase"} - one step forward or back to an earlier phase (the spec's owner
/// or an Admin of the space). The rules of each step live in <see cref="Spec.ChangePhase"/>.
/// </summary>
public static class ChangeSpecPhase
{
    public sealed record Request(int Revision, SpecPhase Phase);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Request Change) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Specs.Phase, Endpoint).WithName("Change spec phase").WithSummary("Move the spec to another phase");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, request), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<SpecSaved>>
    {
        public async ValueTask<Result<SpecSaved>> Handle(Command command, CancellationToken cancellationToken) =>
            await db.ChangeSpecAsync(
                command.SpaceKey,
                command.SpecKey,
                command.ActorId,
                SpecRight.Manage,
                access =>
                {
                    var before = access.Spec.Phase;
                    var changed = access.Spec.ChangePhase(access.Edit(command.Change.Revision, clock.GetUtcNow()), command.Change.Phase);
                    if (!changed.IsFailure)
                        audit.Record(
                            command.ActorId,
                            AuditKind.Spec,
                            $"spec {access.Space.Key}/{access.Spec.Key}",
                            $"phase {before} → {access.Spec.Phase}"
                        );
                    return changed.Touched(_ => "");
                },
                cancellationToken
            );
    }
}
