using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>POST …/specs/{specKey}/requirements - the next requirement (R7), at the end (Editor).</summary>
public static class AddSpecRequirement
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, RequirementInput Input) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Specs.Requirements, Endpoint).WithName("Add spec requirement").WithSummary("Add a requirement");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        RequirementInput request,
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
                        .Spec.AddRequirement(access.Edit(command.Input.Revision, clock.GetUtcNow()), command.Input.Text)
                        .Touched(r => r.Code),
                cancellationToken
            );
    }
}
