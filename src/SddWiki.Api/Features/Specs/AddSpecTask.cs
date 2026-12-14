using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>POST …/specs/{specKey}/tasks - the next task (T11), at the end of its column (Editor).</summary>
public static class AddSpecTask
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, TaskInput Input) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Specs.Tasks, Endpoint).WithName("Add spec task").WithSummary("Add a task");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        TaskInput request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, request), ct)).ToOk();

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
                        .Spec.AddTask(access.Edit(command.Input.Revision, clock.GetUtcNow()), command.Input.Fields)
                        .Touched(t => t.Code);
                },
                cancellationToken
            );
    }
}
