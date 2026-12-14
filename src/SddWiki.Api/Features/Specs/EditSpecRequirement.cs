using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>
/// PUT …/requirements/{code} - new text; an approved requirement whose text changes becomes Changed and the spec gets a
/// new version (Editor).
/// </summary>
public static class EditSpecRequirement
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, string Code, RequirementInput Input)
        : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Specs.Requirement, Endpoint).WithName("Edit spec requirement").WithSummary("Change a requirement");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        string code,
        RequirementInput request,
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
                        .Spec.EditRequirement(access.Edit(command.Input.Revision, clock.GetUtcNow()), command.Code, command.Input.Text)
                        .Touched(r => r.Code),
                cancellationToken
            );
    }
}
