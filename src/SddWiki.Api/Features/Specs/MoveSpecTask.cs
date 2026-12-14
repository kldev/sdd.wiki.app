using System.ComponentModel;
using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>PUT …/tasks/{code}/status {"revision","status","position"} - a move on the board (Editor).</summary>
public static class MoveSpecTask
{
    public sealed record Request(
        int Revision,
        SpecTaskStatus Status,
        [property: Description("Place in the column from 0; omitted: at the end.")] int? Position
    );

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, string Code, Request Move) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Specs.TaskStatus, Endpoint)
            .WithName("Move spec task")
            .WithSummary("Change the status or the place of a task");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        string code,
        Request request,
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
                access =>
                    access
                        .Spec.SetTaskStatus(
                            access.Edit(command.Move.Revision, clock.GetUtcNow()),
                            command.Code,
                            command.Move.Status,
                            command.Move.Position
                        )
                        .Touched(t => t.Code),
                cancellationToken
            );
    }
}
