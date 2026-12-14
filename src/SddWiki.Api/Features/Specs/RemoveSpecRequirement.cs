using System.ComponentModel;
using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>
/// DELETE …/requirements/{code}?revision= - removes it and takes it out of the tasks; an approved one only in the
/// Requirements phase (Editor).
/// </summary>
public static class RemoveSpecRequirement
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, string Code, int Revision) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapDelete(ApiEndpoints.Specs.Requirement, Endpoint).WithName("Remove spec requirement").WithSummary("Remove a requirement");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        string code,
        [Description("The revision of the spec the change is based on.")] int revision,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, code, revision), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<SpecSaved>>
    {
        public async ValueTask<Result<SpecSaved>> Handle(Command command, CancellationToken cancellationToken) =>
            await db.ChangeSpecAsync(
                command.SpaceKey,
                command.SpecKey,
                command.ActorId,
                SpecRight.Edit,
                access => access.Spec.RemoveRequirement(access.Edit(command.Revision, clock.GetUtcNow()), command.Code).Touched(_ => ""),
                cancellationToken
            );
    }
}
