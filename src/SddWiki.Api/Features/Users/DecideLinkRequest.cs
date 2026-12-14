using Mediator;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Audit;
using SddWiki.Api.Security;
using SddWiki.Domain;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>
/// POST /api/users/link-requests/{requestId}/link and .../reject - 204. Linked: the person can sign in with the
/// provider as well as with the password. Rejected: the provider sign-in stays refused.
/// </summary>
public static class DecideLinkRequest
{
    public sealed record Command(Guid AdminId, Guid RequestId, bool Link) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group)
    {
        group
            .MapPost(ApiEndpoints.Users.LinkRequestLink, (Guid requestId, CurrentUser me, ISender sender, CancellationToken ct) =>
                Decide(requestId, true, me, sender, ct)
            )
            .WithName("Link account")
            .WithSummary("Link the identity to the account");
        group
            .MapPost(ApiEndpoints.Users.LinkRequestReject, (Guid requestId, CurrentUser me, ISender sender, CancellationToken ct) =>
                Decide(requestId, false, me, sender, ct)
            )
            .WithName("Reject link")
            .WithSummary("Refuse the identity");
    }

    private static async Task<Results<NoContent, ProblemResult>> Decide(
        Guid requestId,
        bool link,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new Command(me.UserId, requestId, link), ct)).ToNoContent();

    public sealed class Handler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<Command, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(Command command, CancellationToken cancellationToken)
        {
            var request = await db.AccountLinkRequests.SingleOrDefaultAsync(r => r.Id == command.RequestId, cancellationToken);
            if (request is null)
                return Fail.NotFound(new Problem("link.not_found", null, "There is no such link request."));
            var admin = await db.Users.SingleAsync(u => u.Id == command.AdminId, cancellationToken);
            var account = await db.Users.Include(u => u.ExternalIdentities).SingleAsync(u => u.Id == request.UserId, cancellationToken);

            var now = clock.GetUtcNow();
            if (command.Link && account.ExternalIdentities.Any(i => i.Issuer == request.Issuer))
                return Fail.Conflict(new Problem("link.already_linked", null, "The account already has an identity from this provider."));
            var decided = command.Link ? request.Link(admin, account, now) : request.Reject(admin, account, now);
            if (!decided.IsFailure)
                audit.Record(
                    command.AdminId,
                    AuditKind.Account,
                    $"user {account.Login}",
                    command.Link ? $"sign-in with {request.Issuer} linked" : $"link to {request.Issuer} rejected"
                );
            return decided;
        }
    }
}
