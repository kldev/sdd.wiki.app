namespace SddWiki.Domain.Accounts;

public enum LinkRequestStatus
{
    Pending,
    Linked,
    Rejected,
}

/// <summary>
/// Someone signed in through OIDC with the e-mail of an existing local account. The identity is not pinned on its
/// own (anyone could set that address at a provider): an admin links it or rejects it. Until then the person keeps
/// signing in with the password.
/// </summary>
public sealed class AccountLinkRequest
{
    private AccountLinkRequest() { } // EF Core

    public Guid Id { get; private init; }
    public Guid UserId { get; private init; }
    public string Issuer { get; private init; } = "";
    public string Subject { get; private init; } = "";
    public string Email { get; private init; } = "";
    public DateTimeOffset RequestedAt { get; private set; }
    public LinkRequestStatus Status { get; private set; }
    public Guid? DecidedById { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    public static AccountLinkRequest Open(Guid userId, ExternalLogin login, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            Issuer = login.Issuer,
            Subject = login.Subject,
            Email = login.Email ?? "",
            RequestedAt = now,
            Status = LinkRequestStatus.Pending,
        };

    /// <summary>Another attempt while the request waits: only the time moves.</summary>
    public void AskedAgain(DateTimeOffset now) => RequestedAt = now;

    /// <summary>The admin links: the identity goes onto the account, which stays Local and can use both ways.</summary>
    public Result<Done> Link(User admin, User account, DateTimeOffset now)
    {
        var allowed = CheckDecision(admin, account);
        if (allowed.IsFailure)
            return allowed;
        account.LinkIdentity(new ExternalLogin(Issuer, Subject, Email, null, null), now);
        Decide(LinkRequestStatus.Linked, admin, now);
        return Done.Value;
    }

    public Result<Done> Reject(User admin, User account, DateTimeOffset now)
    {
        var allowed = CheckDecision(admin, account);
        if (allowed.IsFailure)
            return allowed;
        Decide(LinkRequestStatus.Rejected, admin, now);
        return Done.Value;
    }

    private Result<Done> CheckDecision(User admin, User account)
    {
        if (admin.Role is not (GlobalRole.Owner or GlobalRole.Admin))
            return Fail.Forbidden(new Problem("user.admin_required", null, "Only an admin or the owner manages accounts."));
        if (account.Id != UserId)
            throw new InvalidOperationException("The link request belongs to another account.");
        // the owner's account is the way in when OIDC fails: only the owner decides about it
        if (account.Role == GlobalRole.Owner && admin.Id != account.Id)
            return Fail.Forbidden(new Problem("user.owner_protected", null, "Only the owner links an identity to the owner's account."));
        if (Status != LinkRequestStatus.Pending)
            return Fail.Conflict(new Problem("link.decided", null, "This request has already been decided."));
        return Done.Value;
    }

    private void Decide(LinkRequestStatus status, User admin, DateTimeOffset now)
    {
        Status = status;
        DecidedById = admin.Id;
        DecidedAt = now;
    }
}
