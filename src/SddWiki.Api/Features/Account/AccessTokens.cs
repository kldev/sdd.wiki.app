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
/// Personal access tokens for agents (Claude through MCP at /mcp): GET /api/me/tokens lists the own tokens, POST creates
/// one and answers its text once, DELETE /api/me/tokens/{id} revokes it at once. Managed only from a signed-in browser:
/// a token cannot create or list tokens.
/// </summary>
public static class AccessTokens
{
    public sealed record Item(
        Guid Id,
        string Name,
        string Hint,
        DateTimeOffset CreatedAt,
        DateTimeOffset? ExpiresAt,
        DateTimeOffset? LastUsedAt,
        bool Active
    );

    /// <param name="Name">What the token is for, e.g. "Claude Code on my laptop".</param>
    /// <param name="LifetimeDays">1 to 365 days; null: until revoked.</param>
    public sealed record CreateRequest(string Name, int? LifetimeDays);

    /// <summary>The new token; <paramref name="Token"/> is shown now and never again.</summary>
    public sealed record Created(Item Item, string Token);

    public sealed record CreateCommand(Guid UserId, CreateRequest Request) : ICommand<Result<Created>>;

    public sealed record RevokeCommand(Guid UserId, Guid TokenId) : ICommand<Result<Done>>;

    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(ApiEndpoints.Account.Tokens, List).RequireAuthorization().WithName("Get my tokens").WithSummary("My access tokens");
        group
            .MapPost(ApiEndpoints.Account.Tokens, Create)
            .RequireAuthorization()
            .WithName("Create token")
            .WithSummary("A new access token");
        group
            .MapDelete(ApiEndpoints.Account.TokenById, Revoke)
            .RequireAuthorization()
            .WithName("Revoke token")
            .WithSummary("Revoke an access token");
    }

    private static async Task<Ok<List<Item>>> List(CurrentUser me, WikiDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var tokens = await db
            .PersonalAccessTokens.AsNoTracking()
            .Where(t => t.UserId == me.UserId && t.RevokedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);
        return TypedResults.Ok(tokens.Select(t => ItemOf(t, now)).ToList());
    }

    private static async Task<Results<Ok<Created>, ProblemResult>> Create(
        CreateRequest request,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new CreateCommand(me.UserId, request), ct)).ToOk();

    private static async Task<Results<NoContent, ProblemResult>> Revoke(
        Guid tokenId,
        CurrentUser me,
        ISender sender,
        CancellationToken ct
    ) => (await sender.Send(new RevokeCommand(me.UserId, tokenId), ct)).ToNoContent();

    private static Item ItemOf(PersonalAccessToken t, DateTimeOffset now) =>
        new(t.Id, t.Name, t.Hint, t.CreatedAt, t.ExpiresAt, t.LastUsedAt, t.IsActive(now));

    public sealed class CreateHandler(WikiDbContext db, TimeProvider clock, AuditLog audit)
        : ICommandHandler<CreateCommand, Result<Created>>
    {
        public ValueTask<Result<Created>> Handle(CreateCommand command, CancellationToken cancellationToken)
        {
            var now = clock.GetUtcNow();
            var created = PersonalAccessToken.Create(command.UserId, command.Request.Name, command.Request.LifetimeDays, now);
            if (!created.TryGet(out var pair, out var failure))
                return ValueTask.FromResult<Result<Created>>(failure);
            db.PersonalAccessTokens.Add(pair.Token);
            audit.Record(
                command.UserId,
                AuditKind.Account,
                $"access token \"{pair.Token.Name}\"",
                $"created for agents (MCP), {pair.Token.Hint}…, "
                    + (pair.Token.ExpiresAt is { } expires ? $"expires {expires:yyyy-MM-dd}" : "no expiry")
            );
            return ValueTask.FromResult<Result<Created>>(new Created(ItemOf(pair.Token, now), pair.Secret));
        }
    }

    public sealed class RevokeHandler(WikiDbContext db, TimeProvider clock, AuditLog audit) : ICommandHandler<RevokeCommand, Result<Done>>
    {
        public async ValueTask<Result<Done>> Handle(RevokeCommand command, CancellationToken cancellationToken)
        {
            // someone else's token answers like a missing one
            var token = await db.PersonalAccessTokens.SingleOrDefaultAsync(
                t => t.Id == command.TokenId && t.UserId == command.UserId && t.RevokedAt == null,
                cancellationToken
            );
            if (token is null)
                return Fail.NotFound(new Problem("token.not_found", null, "There is no such token."));
            token.Revoke(clock.GetUtcNow());
            audit.Record(command.UserId, AuditKind.Account, $"access token \"{token.Name}\"", "revoked");
            return Done.Value;
        }
    }
}
