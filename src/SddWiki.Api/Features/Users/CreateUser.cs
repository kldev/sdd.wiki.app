using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>
/// POST /api/users {"login","fullName","email","role"} - 201 with the account and its temporary password, shown this
/// once: the admin hands it over, the person sets an own one at the first sign-in (within 72 hours).
/// </summary>
public static class CreateUser
{
    public sealed record Request(string? Login, string? FullName, string? Email, GlobalRole? Role);

    public sealed record Response(UserItem User, string TemporaryPassword);

    public sealed record Command(string? Login, string? FullName, string? Email, GlobalRole Role) : ICommand<Result<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapPost(ApiEndpoints.Users.Create, Endpoint).WithName("Create user").WithSummary("New account with a temporary password");

    private static async Task<Results<Created<Response>, ProblemResult>> Endpoint(Request? request, ISender sender, CancellationToken ct)
    {
        var command = new Command(request?.Login, request?.FullName, request?.Email, request?.Role ?? GlobalRole.Member);
        var result = await sender.Send(command, ct);
        return result.TryGet(out var response, out var failure)
            ? TypedResults.Created(ApiEndpoints.Users.Of(response.User.Id), response)
            : ProblemResult.From(failure);
    }

    public sealed class Handler(WikiDbContext db, IPasswordHasher hasher, TimeProvider clock, CurrentUser current, AuditLog audit)
        : ICommandHandler<Command, Result<Response>>
    {
        public async ValueTask<Result<Response>> Handle(Command command, CancellationToken cancellationToken)
        {
            if (command.Role == GlobalRole.Owner)
                return Fail.Invalid(new Problem("user.role_owner", "/role", "The owner role is handed over with Transfer ownership."));

            var login = AccountRules.NormalizeLogin(command.Login);
            if (await db.Users.AnyAsync(u => u.Login == login, cancellationToken))
                return Fail.Conflict(new Problem("user.login_taken", "/login", $"The login {login} is already taken."));

            var temporaryPassword = TemporaryPassword.Generate();
            var created = User.Invite(login, command.FullName, command.Email, command.Role, temporaryPassword, hasher, clock.GetUtcNow());
            if (!created.TryGet(out var user, out var failure))
                return failure;

            db.Users.Add(user);
            audit.Record(current.UserId, AuditKind.Account, $"user {user.Login}", $"created as {user.Role} with a temporary password");
            await db.SaveChangesAsync(cancellationToken);
            return new Response((await db.UserItemAsync(user.Id, cancellationToken))!, temporaryPassword);
        }
    }
}
