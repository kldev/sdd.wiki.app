using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>PATCH …/specs/{specKey} {"revision","title","summary"} - the title and the summary (Editor).</summary>
public static class EditSpecHeader
{
    public sealed record Request(int Revision, string Title, string? Summary);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Request Edit) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPatch(ApiEndpoints.Specs.ByKey, Endpoint).WithName("Edit spec").WithSummary("Change the title and the summary");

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
                        .Spec.EditHeader(access.Edit(command.Edit.Revision, clock.GetUtcNow()), command.Edit.Title, command.Edit.Summary)
                        .Touched(_ => ""),
                cancellationToken
            );
    }
}
