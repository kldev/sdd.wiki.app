using System.ComponentModel;
using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>DELETE …/tasks/{code}?revision= - removes the task (Editor).</summary>
public static class RemoveSpecTask
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, string Code, int Revision) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapDelete(ApiEndpoints.Specs.Task, Endpoint).WithName("Remove spec task").WithSummary("Remove a task");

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
                access => access.Spec.RemoveTask(access.Edit(command.Revision, clock.GetUtcNow()), command.Code).Touched(_ => ""),
                cancellationToken
            );
    }
}
