using Mediator;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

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
