using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Notifications;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>
/// POST …/specs/{specKey}/approvals {"revision","approverId"} - asks a person who can see the space to approve the
/// current phase in this version (the spec's owner or an Admin of the space). Code in the answer: the request's id.
/// </summary>
public static class RequestSpecApproval
{
    public sealed record Request(int Revision, Guid ApproverId);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Request Ask) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Specs.Approvals, Endpoint)
            .WithName("Request spec approval")
            .WithSummary("Ask a person to approve the phase");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, request), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<SpecSaved>>
    {
        public async ValueTask<Result<SpecSaved>> Handle(Command command, CancellationToken cancellationToken) =>
            await db.ChangeSpecAsync(
                command.SpaceKey,
                command.SpecKey,
                command.ActorId,
                SpecRight.Manage,
                async access =>
                {
                    var person = await db.PersonInSpaceAsync(
                        access.Space,
                        command.Ask.ApproverId,
                        SpaceRole.Reader,
                        "/approverId",
                        cancellationToken
                    );
                    if (!person.TryGet(out var approver, out var failure))
                        return failure;
                    var now = clock.GetUtcNow();
                    var requested = access.Spec.RequestApproval(access.Edit(command.Ask.Revision, now), approver.Id);
                    if (requested.TryGet(out var approval, out _))
                    {
                        var (spec, phase) = (access.Spec, Notify.PhaseName(approval.Phase));
                        audit.Record(
                            command.ActorId,
                            AuditKind.Spec,
                            $"spec {access.Space.Key}/{spec.Key}",
                            $"approval of the {phase} (version {approval.SpecVersion}) asked from {approver.Login}"
                        );
                        await db.NotifyAsync(
                            [approval.ApproverId],
                            command.ActorId,
                            NotificationKind.ApprovalRequested,
                            actor =>
                                (
                                    $"Approve {spec.Key} {phase}",
                                    $"{actor} asks you to approve the {phase} of {spec.Key} {spec.Title} (version {approval.SpecVersion})."
                                ),
                            Notify.SpecLink(access.Space.Key, spec.Key),
                            now,
                            cancellationToken
                        );
                    }
                    return await requested.Touched(a => a.Id.ToString());
                },
                cancellationToken
            );
    }
}
