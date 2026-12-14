using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>
/// POST /api/me/password {"currentPassword","newPassword"} - 204; every other session of the account ends,
/// so a password changed because it leaked also signs out whoever used it.
/// </summary>
public static class ChangePassword
{
    public sealed record Request(string? CurrentPassword, string? NewPassword);

    public sealed record Command(Guid UserId, Guid SessionId, string? CurrentPassword, string? NewPassword) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Account.Password, Endpoint)
            .RequireAuthorization()
            .WithName("Change password")
            .WithSummary("Change the own password and sign out other devices");

    private static async Task<Results<NoContent, ProblemResult>> Endpoint(
        Request? request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, me.SessionId, request?.CurrentPassword, request?.NewPassword), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, PasswordPolicy policy, IPasswordHasher hasher, TimeProvider clock, AuditLog audit)
        : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var user = await db.Users.FindAsync([command.UserId], cancellationToken);
            if (user is null)
                return Fail.NotFound(new Problem("account.not_found", null, "The account no longer exists."));

            var now = clock.GetUtcNow();
            var changed = user.ChangePassword(command.CurrentPassword, command.NewPassword, policy, hasher, now);
            if (changed.IsFailure)
                return changed;

            var others = await db
                .Sessions.Where(s => s.UserId == user.Id && s.Id != command.SessionId && s.EndedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var session in others)
                session.End(now);
            audit.Record(user.Id, AuditKind.Account, $"user {user.Login}", $"changed own password, {others.Count} other session(s) ended");
            return Done.Value;
        }
    }
}
