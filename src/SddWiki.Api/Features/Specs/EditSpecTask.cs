using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>PUT …/tasks/{code} - every field of the task; a new status moves it to the end of that column (Editor).</summary>
public static class EditSpecTask
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, string Code, TaskInput Input) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Specs.Task, Endpoint).WithName("Edit spec task").WithSummary("Change a task");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        string code,
        TaskInput request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, code, request), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<SpecSaved>>
    {
        public async ValueTask<Result<SpecSaved>> Handle(Command command, CancellationToken cancellationToken) =>
            await db.ChangeSpecAsync(
                command.SpaceKey,
                command.SpecKey,
                command.ActorId,
                SpecRight.Edit,
                async access =>
                {
                    if (await TaskAssignee.CheckAsync(db, access, command.Input.AssigneeId, cancellationToken) is { } failure)
                        return failure;
                    return await access
                        .Spec.EditTask(access.Edit(command.Input.Revision, clock.GetUtcNow()), command.Code, command.Input.Fields)
                        .Touched(t => t.Code);
                },
                cancellationToken
            );
    }
}
