using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>
/// POST /api/spaces/{spaceKey}/specs/{specKey}/phase {"phase"} - 204: one step forward or back to an earlier phase
/// (the spec's owner or an Admin of the space). The rules of each step live in <see cref="Spec.ChangePhase"/>.
/// </summary>
public static class ChangeSpecPhase
{
    public sealed record Request(SpecPhase Phase);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, SpecPhase Phase) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Specs.Phase, Endpoint).WithName("Change spec phase").WithSummary("Move the spec to another phase");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, request.Phase), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.SpecForAsync(command.SpaceKey, command.SpecKey, command.ActorId, SpaceRole.Editor, cancellationToken);
            if (!found.TryGet(out var access, out var failure))
                return failure;
            if (!access.CanManage)
                return SpecViews.NotManager();
            return access.Spec.ChangePhase(command.Phase, command.ActorId, clock.GetUtcNow()).Map(_ => Done.Value);
        }
    }
}

/// <summary>
/// POST /api/spaces/{spaceKey}/specs/{specKey}/approvals {"approverId"} - 200 with the request: asks a person who can
/// see the space to approve the current phase in this version (the spec's owner or an Admin of the space).
/// </summary>
public static class RequestSpecApproval
{
    public sealed record Request(Guid ApproverId);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Guid ApproverId) : ICommand<Result<Guid>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Specs.Approvals, Endpoint)
            .WithName("Request spec approval")
            .WithSummary("Ask a person to approve the phase");

    private static async Task<Results<Ok<Guid>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, request.ApproverId), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Guid>>
    {
        public async ValueTask<Result<Guid>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.SpecForAsync(command.SpaceKey, command.SpecKey, command.ActorId, SpaceRole.Editor, cancellationToken);
            if (!found.TryGet(out var access, out var failure))
                return failure;
            if (!access.CanManage)
                return SpecViews.NotManager();

            var approver = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == command.ApproverId, cancellationToken);
            if (approver is null || SpaceAccess.RoleOf(access.Space, approver) is null)
                return Fail.Invalid(
                    new Problem("spec.approver_invalid", "/approverId", "The approver must be an active person who can see this space.")
                );
            return access.Spec.RequestApproval(approver.Id, command.ActorId, clock.GetUtcNow()).Map(a => a.Id);
        }
    }
}

/// <summary>
/// POST /api/spaces/{spaceKey}/specs/{specKey}/approvals/{approvalId}/decision {"decision","comment"} - 204: the
/// person asked approves or rejects (a rejection says why). Not in an archived space.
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

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Done>>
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
            return access
                .Spec.Decide(command.ApprovalId, command.ActorId, command.Decision, command.Comment, clock.GetUtcNow())
                .Map(_ => Done.Value);
        }
    }
}

/// <summary>Specs (/api/specs and /api/spaces/{key}/specs): read from the pages, phases and approvals kept here.</summary>
internal sealed class SpecsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Specs").RequireAuthorization();

        GetSpecs.Map(group);
        GetSpec.Map(group);
        ChangeSpecPhase.Map(group);
        RequestSpecApproval.Map(group);
        DecideSpecApproval.Map(group);
    }
}
