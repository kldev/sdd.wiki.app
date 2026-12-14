using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>PUT …/specs/{specKey}/owner {"revision","ownerId"} - hands the spec to an Editor of the space (owner or Admin).</summary>
public static class ChangeSpecOwner
{
    public sealed record Request(int Revision, Guid OwnerId);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Request Edit) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Specs.Owner, Endpoint).WithName("Change spec owner").WithSummary("Hand the spec to someone else");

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
                async access =>
                {
                    var person = await db.PersonInSpaceAsync(
                        access.Space,
                        command.Edit.OwnerId,
                        SpaceRole.Editor,
                        "/ownerId",
                        cancellationToken
                    );
                    if (!person.TryGet(out var owner, out var failure))
                        return failure;
                    var changed = access.Spec.ChangeOwner(access.Edit(command.Edit.Revision, clock.GetUtcNow()), owner.Id, owner.FullName);
                    if (!changed.IsFailure)
                        audit.Record(
                            command.ActorId,
                            AuditKind.Spec,
                            $"spec {access.Space.Key}/{access.Spec.Key}",
                            $"owner is now {owner.Login}"
                        );
                    return await changed.Touched(_ => "");
                },
                cancellationToken
            );
    }
}
