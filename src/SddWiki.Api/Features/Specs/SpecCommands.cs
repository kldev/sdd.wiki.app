using System.ComponentModel;
using Mediator;
using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;
using SddWiki.Persistence.Specs;

namespace SddWiki.Api.Features.Specs;

/// <summary>POST /api/spaces/{spaceKey}/specs {"title","summary"} - 201: a new spec in Requirements; its creator owns it (Editor).</summary>
public static class CreateSpec
{
    public sealed record Request(string Title, string? Summary);

    public sealed record Command(Guid ActorId, string SpaceKey, string Title, string? Summary) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Specs.Create, Endpoint).WithName("Create spec").WithSummary("A new spec in the space");

    private static async Task<Results<Created<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    )
    {
        var result = await sender.Send(new Command(me.UserId, spaceKey, request.Title, request.Summary), ct);
        return result.TryGet(out var saved, out var failure)
            ? TypedResults.Created(ApiEndpoints.Specs.Of(spaceKey.ToLowerInvariant(), saved.Key), saved)
            : ProblemResult.From(failure);
    }

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<SpecSaved>>
    {
        public async ValueTask<Result<SpecSaved>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.SpaceWithRoleAsync(command.SpaceKey, command.ActorId, SpaceRole.Editor, cancellationToken);
            if (!found.TryGet(out var access, out var failure))
                return failure;
            var number = await db.NextSpecNumberAsync(access.Space.Id, cancellationToken);
            var created = Spec.Create(
                access.Space.Id,
                number,
                command.Title,
                command.Summary,
                command.ActorId,
                clock.GetUtcNow(),
                ChangeOrigin.Current
            );
            if (!created.TryGet(out var spec, out failure))
                return failure;
            db.Specs.Add(spec);
            return new SpecSaved(spec.Key, null, spec.Revision);
        }
    }
}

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

/// <summary>PUT …/specs/{specKey}/owner {"revision","ownerId"} - hands the spec to an Editor of the space (owner or Admin).</summary>
public static class ChangeSpecOwner
{
    public sealed record Request(int Revision, Guid OwnerId);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Request Edit) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Specs.Owner, Endpoint).WithName("Change spec owner").WithSummary("Hand the spec to someone else");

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
                SpecRight.Manage,
                async access =>
                {
                    var person = await db.PersonInSpaceAsync(
                        access.Space,
                        command.Edit.OwnerId,
                        SpaceRole.Editor,
                        "/ownerId",
                        cancellationToken
                    );
                    if (!person.TryGet(out var owner, out var failure))
                        return failure;
                    return await access
                        .Spec.ChangeOwner(access.Edit(command.Edit.Revision, clock.GetUtcNow()), owner.Id, owner.FullName)
                        .Touched(_ => "");
                },
                cancellationToken
            );
    }
}

/// <summary>DELETE …/specs/{specKey} - 204: the spec with everything in it; its number is not given again (Admin of the space).</summary>
public static class DeleteSpec
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapDelete(ApiEndpoints.Specs.ByKey, Endpoint).WithName("Delete spec").WithSummary("Delete the spec");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var found = await db.SpecWithRightAsync(
                command.SpaceKey,
                command.SpecKey,
                command.ActorId,
                SpecRight.Delete,
                cancellationToken
            );
            if (!found.TryGet(out var access, out var failure))
                return failure;
            db.Specs.Remove(access.Spec);
            return Done.Value;
        }
    }
}

/// <summary>A requirement as the screen sends it; a criterion keeps its code when its number is sent back.</summary>
public sealed record RequirementInput(int Revision, string Title, string? Story, IReadOnlyList<CriterionText>? Criteria)
{
    internal RequirementText Text => new(Title, Story, Criteria ?? []);
}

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

/// <summary>
/// DELETE …/requirements/{code}?revision= - removes it and takes it out of the tasks; an approved one only in the
/// Requirements phase (Editor).
/// </summary>
public static class RemoveSpecRequirement
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, string Code, int Revision) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapDelete(ApiEndpoints.Specs.Requirement, Endpoint).WithName("Remove spec requirement").WithSummary("Remove a requirement");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        string code,
        [Description("The revision of the spec the change is based on.")] int revision,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, code, revision), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<SpecSaved>>
    {
        public async ValueTask<Result<SpecSaved>> Handle(Command command, CancellationToken cancellationToken) =>
            await db.ChangeSpecAsync(
                command.SpaceKey,
                command.SpecKey,
                command.ActorId,
                SpecRight.Edit,
                access => access.Spec.RemoveRequirement(access.Edit(command.Revision, clock.GetUtcNow()), command.Code).Touched(_ => ""),
                cancellationToken
            );
    }
}

/// <summary>PUT …/requirements/order {"revision","codes"} - the requirements in a new order; every code once (Editor).</summary>
public static class ReorderSpecRequirements
{
    public sealed record Request(int Revision, IReadOnlyList<string> Codes);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Request Order) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Specs.RequirementOrder, Endpoint)
            .WithName("Reorder spec requirements")
            .WithSummary("Put the requirements in a new order");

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
                        .Spec.ReorderRequirements(access.Edit(command.Order.Revision, clock.GetUtcNow()), command.Order.Codes ?? [])
                        .Touched(_ => ""),
                cancellationToken
            );
    }
}

/// <summary>A task as the screen sends it; Covers are requirement codes (R1, R3), the assignee someone who sees the space.</summary>
public sealed record TaskInput(
    int Revision,
    string Title,
    string? Notes,
    SpecTaskStatus? Status,
    Guid? AssigneeId,
    int? EstimateHours,
    string? PullRequest,
    IReadOnlyList<string>? Covers
)
{
    internal TaskFields Fields => new(Title, Notes, Status ?? SpecTaskStatus.Todo, AssigneeId, EstimateHours, PullRequest, Covers ?? []);
}

internal static class TaskAssignee
{
    /// <summary>No assignee, or an active person who can see the space.</summary>
    public static async Task<Failure?> CheckAsync(WikiDbContext db, SpecAccess access, Guid? assigneeId, CancellationToken ct)
    {
        if (assigneeId is not { } id)
            return null;
        var person = await db.PersonInSpaceAsync(access.Space, id, SpaceRole.Reader, "/assigneeId", ct);
        return person.TryGet(out _, out var failure) ? null : (Failure?)failure;
    }
}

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

/// <summary>PUT …/tasks/{code} - every field of the task; a new status moves it to the end of that column (Editor).</summary>
public static class EditSpecTask
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, string Code, TaskInput Input) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Specs.Task, Endpoint).WithName("Edit spec task").WithSummary("Change a task");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        string code,
        TaskInput request,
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
                    if (await TaskAssignee.CheckAsync(db, access, command.Input.AssigneeId, cancellationToken) is { } failure)
                        return failure;
                    return await access
                        .Spec.EditTask(access.Edit(command.Input.Revision, clock.GetUtcNow()), command.Code, command.Input.Fields)
                        .Touched(t => t.Code);
                },
                cancellationToken
            );
    }
}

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

/// <summary>DELETE …/tasks/{code}?revision= - removes the task (Editor).</summary>
public static class RemoveSpecTask
{
    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, string Code, int Revision) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapDelete(ApiEndpoints.Specs.Task, Endpoint).WithName("Remove spec task").WithSummary("Remove a task");

    private static async Task<Results<Ok<SpecSaved>, ProblemResult>> Endpoint(
        string spaceKey,
        string specKey,
        string code,
        [Description("The revision of the spec the change is based on.")] int revision,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, specKey, code, revision), ct)).ToOk();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<SpecSaved>>
    {
        public async ValueTask<Result<SpecSaved>> Handle(Command command, CancellationToken cancellationToken) =>
            await db.ChangeSpecAsync(
                command.SpaceKey,
                command.SpecKey,
                command.ActorId,
                SpecRight.Edit,
                access => access.Spec.RemoveTask(access.Edit(command.Revision, clock.GetUtcNow()), command.Code).Touched(_ => ""),
                cancellationToken
            );
    }
}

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

/// <summary>
/// POST …/specs/{specKey}/phase {"revision","phase"} - one step forward or back to an earlier phase (the spec's owner
/// or an Admin of the space). The rules of each step live in <see cref="Spec.ChangePhase"/>.
/// </summary>
public static class ChangeSpecPhase
{
    public sealed record Request(int Revision, SpecPhase Phase);

    public sealed record Command(Guid ActorId, string SpaceKey, string SpecKey, Request Change) : ICommand<Result<SpecSaved>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Specs.Phase, Endpoint).WithName("Change spec phase").WithSummary("Move the spec to another phase");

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
                SpecRight.Manage,
                access =>
                    access.Spec.ChangePhase(access.Edit(command.Change.Revision, clock.GetUtcNow()), command.Change.Phase).Touched(_ => ""),
                cancellationToken
            );
    }
}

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

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<SpecSaved>>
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
                    return await access
                        .Spec.RequestApproval(access.Edit(command.Ask.Revision, clock.GetUtcNow()), approver.Id)
                        .Touched(a => a.Id.ToString());
                },
                cancellationToken
            );
    }
}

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

/// <summary>Specs (/api/specs and /api/spaces/{key}/specs): records in a space, edited here, exported as Markdown.</summary>
internal sealed class SpecsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Specs").RequireAuthorization();

        GetSpecs.Map(group);
        GetSpec.Map(group);
        GetSpecDesignVersions.Map(group);
        ExportSpec.Map(group);
        CreateSpec.Map(group);
        EditSpecHeader.Map(group);
        ChangeSpecOwner.Map(group);
        DeleteSpec.Map(group);
        AddSpecRequirement.Map(group);
        EditSpecRequirement.Map(group);
        RemoveSpecRequirement.Map(group);
        ReorderSpecRequirements.Map(group);
        AddSpecTask.Map(group);
        EditSpecTask.Map(group);
        MoveSpecTask.Map(group);
        RemoveSpecTask.Map(group);
        SaveSpecDesign.Map(group);
        ChangeSpecPhase.Map(group);
        RequestSpecApproval.Map(group);
        DecideSpecApproval.Map(group);
        GetPeople.Map(group);
    }
}
