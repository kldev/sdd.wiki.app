using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Features.Notifications;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Notifications;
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

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Done>>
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
            var before = found.Space.Members.SingleOrDefault(m => m.UserId == person.Id)?.Role;
            var isMember = before is not null;
            if (!isMember && person.Status == UserStatus.Disabled)
                return Fail.Conflict(new Problem("user.disabled", null, "The account is disabled: enable it before adding it to a space."));

            var now = clock.GetUtcNow();
            var set = found.Space.SetMember(person.Id, command.Role, command.ActorId, now);
            if (set.TryGet(out _, out _) && before != command.Role)
            {
                audit.Record(
                    command.ActorId,
                    AuditKind.Permission,
                    $"space {found.Space.Key}: user {person.Login}",
                    isMember ? $"role {before} → {command.Role}" : $"added as {command.Role}"
                );
                var (name, role) = (found.Space.Name, command.Role);
                await db.NotifyAsync(
                    [person.Id],
                    command.ActorId,
                    NotificationKind.SpaceAccess,
                    actor =>
                        isMember
                            ? ($"Your role in {name} is now {role}", $"{actor} changed your role in {name} to {role}.")
                            : ($"You were added to {name}", $"{actor} added you to {name} as {role}."),
                    Notify.SpaceLink(found.Space.Key),
                    now,
                    cancellationToken
                );
            }
            return set;
        }
    }
}
