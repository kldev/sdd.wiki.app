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
/// POST /api/auth/sign-in {"login","password","keepSignedIn"} - 200 with the profile and the session cookie.
/// A wrong login or password is one answer (401) whether or not the login exists; the 5th wrong password locks the account.
/// </summary>
public static class SignIn
{
    public sealed record Request(string? Login, string? Password, bool KeepSignedIn);

    public sealed record Command(string? Login, string? Password, bool KeepSignedIn, string? Device, string? IpAddress)
        : ICommand<Result<Outcome>>;

    /// <summary>Always a success for the transaction: a refused attempt still saves the counter and the lock.</summary>
    public sealed record Outcome(SignInCheck Check, Profile? Profile, SessionTicket? Ticket);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Auth.SignIn, Endpoint)
            .AllowAnonymous()
            .WithName("Sign in")
            .WithSummary("Sign in with login and password");

    private static async Task<Results<Ok<Profile>, ProblemResult>> Endpoint(
        Request? request,
        HttpContext http,
        ISender sender,
        CancellationToken ct
    )
    {
        var command = new Command(
            request?.Login,
            request?.Password,
            request?.KeepSignedIn ?? false,
            http.Request.Headers.UserAgent.ToString(),
            http.Connection.RemoteIpAddress?.ToString()
        );
        var result = await sender.Send(command, ct);
        if (!result.TryGet(out var outcome, out var failure))
            return ProblemResult.From(failure);

        switch (outcome.Check)
        {
            case SignedIn or PasswordChangeRequired when outcome is { Ticket: { } ticket, Profile: { } profile }:
                await SessionCookie.SignInAsync(http, ticket);
                return TypedResults.Ok(profile);
            case AccountLocked:
                return ProblemResult.Forbidden(
                    new Problem(
                        "auth.account_locked",
                        null,
                        "The account is locked after too many wrong passwords. Ask an admin to unlock it."
                    )
                );
            case AccountDisabled:
                return ProblemResult.Forbidden(new Problem("auth.account_disabled", null, "The account is disabled."));
            case TemporaryPasswordExpired:
                return ProblemResult.Forbidden(
                    new Problem("auth.temporary_password_expired", null, "The temporary password has expired. Ask an admin for a new one.")
                );
            default:
                return ProblemResult.Unauthorized(new Problem("auth.wrong_credentials", null, "Wrong login or password."));
        }
    }

    public sealed class Handler(WikiDbContext db, IPasswordHasher hasher, TimeProvider clock, AuditLog audit)
        : ICommandHandler<Command, Result<Outcome>>
    {
        public async ValueTask<Result<Outcome>> Handle(Command command, CancellationToken cancellationToken)
        {
            var login = AccountRules.NormalizeLogin(command.Login);
            var password = command.Password ?? "";
            var user = await db.Users.SingleOrDefaultAsync(u => u.Login == login, cancellationToken);
            if (user is null)
            {
                hasher.Verify(password, null); // same time as a wrong password: the answer does not tell the login exists
                audit.Record(null, AuditKind.SignInFailed, "password sign-in", "unknown login", AuditResult.Refused, login);
                return new Outcome(new WrongPassword(), null, null);
            }

            var now = clock.GetUtcNow();
            var wasLocked = user.Status == UserStatus.Locked;
            var check = user.SignIn(password, hasher, now);
            if (check is not (SignedIn or PasswordChangeRequired))
            {
                audit.Record(user.Id, AuditKind.SignInFailed, "password sign-in", Reason(check), AuditResult.Refused, login);
                if (!wasLocked && user.Status == UserStatus.Locked)
                    audit.Record(user.Id, AuditKind.AccountLocked, $"user {user.Login}", "too many wrong passwords");
                return new Outcome(check, null, null);
            }
            audit.Record(user.Id, AuditKind.SignIn, "password sign-in", command.KeepSignedIn ? "kept signed in" : null);

            var session = Session.Start(user.Id, SignInMethod.Password, command.KeepSignedIn, command.Device, command.IpAddress, now);
            db.Sessions.Add(session);
            var ticket = new SessionTicket(user.Id, session.Id, session.Persistent, session.ExpiresAt, user.MustChangePassword);
            return new Outcome(check, user.ToProfile(), ticket);
        }

        private static string Reason(SignInCheck check) =>
            check switch
            {
                AccountLocked => "account locked",
                AccountDisabled => "account disabled",
                TemporaryPasswordExpired => "temporary password expired",
                _ => "wrong password",
            };
    }
}
