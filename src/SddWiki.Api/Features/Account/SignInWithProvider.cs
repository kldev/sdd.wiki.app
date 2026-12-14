using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Account;

/// <summary>
/// The person came back from the OIDC provider (no endpoint of its own: OidcEvents sends it). Decides with
/// <see cref="ExternalSignIn"/> and either starts a session or says why not; a waiting link request is saved either way.
/// </summary>
public static class SignInWithProvider
{
    public sealed record Command(ExternalLogin Login, string? Device, string? IpAddress) : ICommand<Result<Outcome>>;

    /// <summary>A ticket for the cookie, or the reason shown on the sign-in page. Always a success for the transaction.</summary>
    public sealed record Outcome(SessionTicket? Ticket, Problem? Refusal);

    private const int MaxLoginTries = 50;

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Outcome>>
    {
        public async ValueTask<Result<Outcome>> Handle(Command command, CancellationToken cancellationToken)
        {
            var decided = await DecideAsync(command, cancellationToken);
            if (decided.TryGet(out var outcome, out _))
            {
                var target = $"sign-in with {HostOf(command.Login.Issuer)}";
                if (outcome.Ticket is { } ticket)
                    audit.Record(ticket.UserId, AuditKind.SignIn, target);
                else
                    audit.Record(null, AuditKind.SignInFailed, target, outcome.Refusal?.Detail, AuditResult.Refused, command.Login.Email);
            }
            return decided;
        }

        private static string HostOf(string issuer) => Uri.TryCreate(issuer, UriKind.Absolute, out var uri) ? uri.Host : issuer;

        private async Task<Result<Outcome>> DecideAsync(Command command, CancellationToken cancellationToken)
        {
            var login = command.Login;
            var now = clock.GetUtcNow();
            if (login.Issuer.Length == 0 || login.Subject.Length == 0)
                return Refused("auth.oidc_failed", "The provider's answer had no issuer or subject.");

            var settings = await db.OidcSettings.SingleOrDefaultAsync(cancellationToken) ?? OidcSettings.Empty(now);
            var pinnedTo = await db
                .Users.Include(u => u.ExternalIdentities)
                .SingleOrDefaultAsync(
                    u => u.ExternalIdentities.Any(i => i.Issuer == login.Issuer && i.Subject == login.Subject),
                    cancellationToken
                );
            var email = login.Email?.Trim().ToLowerInvariant();
            // e-mails compare without case; the pattern is escaped, so "_" and "%" in an address match only themselves
            var sameEmail =
                pinnedTo is null && email is not null
                    ? await db
                        .Users.Where(u => EF.Functions.ILike(u.Email, EscapeLike(email), "\\"))
                        .OrderBy(u => u.CreatedAt)
                        .FirstOrDefaultAsync(cancellationToken)
                    : null;

            switch (ExternalSignIn.Decide(settings, login, pinnedTo, sameEmail))
            {
                case UseAccount use:
                    var check = use.Account.SignInExternally(login, now);
                    return check is SignedIn or PasswordChangeRequired ? StartSession(use.Account, now, command) : RefusedFor(check);

                case WaitForLink wait:
                    var pending = await db.AccountLinkRequests.SingleOrDefaultAsync(
                        r => r.Issuer == login.Issuer && r.Subject == login.Subject && r.Status == LinkRequestStatus.Pending,
                        cancellationToken
                    );
                    if (pending is null)
                        db.AccountLinkRequests.Add(AccountLinkRequest.Open(wait.Account.Id, login, now));
                    else
                        pending.AskedAgain(now);
                    return Refused(
                        "auth.oidc_link_pending",
                        "You already have an account with this e-mail. An admin must link it; until then sign in with your password."
                    );

                case CreateAccount:
                    var created = User.Provision(await FreeLoginAsync(AccountRules.LoginFromEmail(email!), cancellationToken), login, now);
                    if (!created.TryGet(out var user, out var failure))
                        return new Outcome(null, failure.Problems[0]);
                    db.Users.Add(user);
                    return StartSession(user, now, command);

                case Refuse refuse:
                    return new Outcome(null, refuse.Problem);

                default:
                    throw new InvalidOperationException("Unknown decision.");
            }
        }

        private Outcome StartSession(User user, DateTimeOffset now, Command command)
        {
            var session = Session.Start(user.Id, SignInMethod.Oidc, persistent: false, command.Device, command.IpAddress, now);
            db.Sessions.Add(session);
            return new Outcome(
                new SessionTicket(user.Id, session.Id, session.Persistent, session.ExpiresAt, user.MustChangePassword),
                null
            );
        }

        private async Task<string> FreeLoginAsync(string wanted, CancellationToken ct)
        {
            var taken = await db.Users.Where(u => u.Login.StartsWith(wanted)).Select(u => u.Login).ToListAsync(ct);
            for (var n = 1; n <= MaxLoginTries; n++)
            {
                var candidate = n == 1 ? wanted : $"{wanted}-{n}";
                if (!taken.Contains(candidate))
                    return candidate;
            }
            return $"{wanted}-{Guid.NewGuid().ToString("N")[..3]}";
        }

        private static Outcome RefusedFor(SignInCheck check) =>
            new(
                null,
                check switch
                {
                    AccountDisabled => new Problem("auth.account_disabled", null, "The account is disabled."),
                    AccountLocked => new Problem("auth.account_locked", null, "The account is locked. Ask an admin to unlock it."),
                    _ => new Problem("auth.oidc_failed", null, "Signing in failed."),
                }
            );

        private static string EscapeLike(string text) => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

        private static Result<Outcome> Refused(string code, string detail) => new Outcome(null, new Problem(code, null, detail));
    }
}
