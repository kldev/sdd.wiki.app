using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Notifications;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>
/// POST …/approvals/{approvalId}/decision {"decision","comment"} - 204: the person asked approves or rejects (a
/// rejection says why). No revision: the request names its version. Not in an archived space.
/// </summary>
public static class DecideSpecApproval
{
    public sealed record Request(ApprovalDecision Decision, string? Comment);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Guid ApprovalId, ApprovalDecision Decision, string? Comment)
        : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Specs.Decision, Endpoint).WithName("Decide spec approval").WithSummary("Approve or reject");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        Guid approvalId,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, approvalId, request.Decision, request.Comment), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            if (!Enum.IsDefined(command.Decision))
                return Fail.Invalid(new Problem("spec.decision_invalid", "/decision", "Decision: Approve or Reject."));
            var found = await db.SpecForAsync(command.SpaceKey, command.SpecKey, command.ActorId, SpaceRole.Reader, cancellationToken);
            if (!found.TryGet(out var access, out var failure))
                return failure;
            if (access.Space.IsArchived)
                return Fail.Forbidden(new Problem("space.archived", null, "The space is archived and read-only."));
            var now = clock.GetUtcNow();
            var decided = access.Spec.Decide(command.ApprovalId, command.ActorId, command.Decision, command.Comment, now);
            if (decided.TryGet(out var approval, out _))
            {
                var (spec, phase) = (access.Spec, Notify.PhaseName(approval.Phase));
                var approved = command.Decision == ApprovalDecision.Approve;
                audit.Record(
                    command.ActorId,
                    AuditKind.Spec,
                    $"spec {access.Space.Key}/{spec.Key}",
                    approved
                        ? $"{phase} (version {approval.SpecVersion}) approved"
                        : $"{phase} (version {approval.SpecVersion}) rejected: {approval.Comment}"
                );
                await db.NotifyAsync(
                    [approval.RequestedById],
                    command.ActorId,
                    NotificationKind.ApprovalDecided,
                    actor =>
                        approved
                            ? (
                                $"{spec.Key} {phase} approved",
                                $"{actor} approved the {phase} of {spec.Key} {spec.Title} (version {approval.SpecVersion})."
                            )
                            : (
                                $"{spec.Key} {phase} rejected",
                                $"{actor} rejected the {phase} of {spec.Key} {spec.Title}: {approval.Comment}"
                            ),
                    Notify.SpecLink(access.Space.Key, spec.Key),
                    now,
                    cancellationToken
                );
            }
            return decided.Map(_ => Done.Value);
        }
    }
}
