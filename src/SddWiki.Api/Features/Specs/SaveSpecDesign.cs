using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>PUT …/specs/{specKey}/design {"revision","body","note"} - a new version of the design (Editor).</summary>
public static class SaveSpecDesign
{
    public sealed record Request(int Revision, string Body, string? Note);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Request Design) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Specs.Design, Endpoint).WithName("Save spec design").WithSummary("Save a new version of the design");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        Request request,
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
                access =>
                    access
                        .Spec.SaveDesign(
                            access.Edit(command.Design.Revision, clock.GetUtcNow()),
                            command.Design.Body ?? "",
                            command.Design.Note
                        )
                        .Touched(_ => ""),
                cancellationToken
            );
    }
}
