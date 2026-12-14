using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Notifications;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Specs;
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
                async access =>
                {
                    var (spec, now) = (access.Spec, clock.GetUtcNow());
                    var before = spec
                        .Requirements.FirstOrDefault(r => string.Equals(r.Code, command.Code, StringComparison.OrdinalIgnoreCase))
                        ?.State;
                    var edited = spec.EditRequirement(access.Edit(command.Input.Revision, now), command.Code, command.Input.Text);
                    // the first change after the approval: the owner and the people on the tasks covering it should know
                    if (
                        edited.TryGet(out var requirement, out _)
                        && before == RequirementState.Approved
                        && requirement.State == RequirementState.Changed
                    )
                        await db.NotifyAsync(
                            spec.Tasks.Where(t => t.CoveredRequirementIds.Contains(requirement.Id))
                                .Select(t => t.AssigneeId)
                                .OfType<Guid>()
                                .Append(spec.OwnerId),
                            command.ActorId,
                            NotificationKind.RequirementChanged,
                            actor =>
                                (
                                    $"{spec.Key} {requirement.Code} changed after approval",
                                    $"{actor} changed {requirement.Code} {requirement.Title} in {spec.Key} {spec.Title}. It needs a new approval; check the tasks that cover it."
                                ),
                            Notify.SpecLink(access.Space.Key, spec.Key),
                            now,
                            cancellationToken
                        );
                    return await edited.Touched(r => r.Code);
                },
                cancellationToken
            );
    }
}
