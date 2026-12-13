using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>
/// PUT /api/spaces/{spaceKey}/members/{userId} {"role"} - 204: adds the person or changes their role (Admin of the
/// space). The last Admin of a space keeps the role. Archived spaces are frozen.
/// </summary>
public static class SetSpaceMember
{
    public sealed record Request(SpaceRole Role);

    public sealed record Command(Guid ActorId, string SpaceKey, Guid UserId, SpaceRole Role) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPut(ApiEndpoints.Spaces.MemberById, Endpoint).WithName("Set space member").WithSummary("Add a member or change the role");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        string spaceKey,
        Guid userId,
        Request request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, spaceKey, userId, request.Role), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            if (!Enum.IsDefined(command.Role))
                return Fail.Invalid(new Problem("space.role_invalid", "/role", "Role: Admin, Editor or Reader."));

            var access = await db.SpaceWithRoleAsync(command.SpaceKey, command.ActorId, SpaceRole.Admin, cancellationToken);
            if (!access.TryGet(out var found, out var failure))
                return failure;

            var person = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == command.UserId, cancellationToken);
            if (person is null)
                return Fail.NotFound(new Problem("user.not_found", null, "There is no such account."));
            var isMember = found.Space.Members.Any(m => m.UserId == person.Id);
            if (!isMember && person.Status == UserStatus.Disabled)
                return Fail.Conflict(new Problem("user.disabled", null, "The account is disabled: enable it before adding it to a space."));

            return found.Space.SetMember(person.Id, command.Role, command.ActorId, clock.GetUtcNow());
        }
    }
}
