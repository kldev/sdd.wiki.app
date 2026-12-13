using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Users;

/// <summary>GET /api/users?status=Locked&amp;search=nair - every account, owner first, then by name.</summary>
public static class GetUsers
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Users.List, Endpoint).WithName("Get users").WithSummary("Accounts, filtered by status or text");

    private static async Task<Ok<List<UserItem>>> Endpoint(
        WikiDbContext db,
        [Description("Only accounts in this status.")] UserStatus? status,
        [Description("Part of the login, name or e-mail.")] string? search,
        [Description("Only accounts created by an external sign-in that nobody has given roles yet.")] bool? newFromProvider,
        CancellationToken ct
    )
    {
        var users = db.Users.AsNoTracking();
        if (status is { } wanted)
            users = users.Where(u => u.Status == wanted);
        if (newFromProvider == true)
            users = users.Where(u => u.AuthSource == AuthSource.Oidc && u.RolesReviewedAt == null);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("%", "\\%").Replace("_", "\\_") + "%";
            users = users.Where(u =>
                EF.Functions.ILike(u.Login, pattern) || EF.Functions.ILike(u.FullName, pattern) || EF.Functions.ILike(u.Email, pattern)
            );
        }
        var items = await users.OrderBy(u => u.Role == GlobalRole.Owner ? 0 : 1).ThenBy(u => u.FullName).Items().ToListAsync(ct);
        return TypedResults.Ok(items);
    }
}
