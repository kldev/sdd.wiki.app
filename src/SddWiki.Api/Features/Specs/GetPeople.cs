using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Security;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>A person for a picker, with their role in the space (no e-mail).</summary>
public sealed record PersonItem(Guid Id, string Login, string FullName, SpaceRole Role);

/// <summary>
/// GET /api/people?space=&amp;query= - active people who can see the space, for an approver or a task assignee; by login
/// or name, at most 20. Anyone who sees the space may ask.
/// </summary>
public static class GetPeople
{
    private const int Limit = 20;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.People.Search, Endpoint).WithName("Get people").WithSummary("People who can see a space");

    private static async Task<Results<Ok<List<PersonItem>>, ProblemResult>> Endpoint(
        [Description("The space (its key).")] string space,
        [Description("Part of the login or the name; omitted: the first 20.")] string? query,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var found = await db.SpaceWithRoleAsync(space, current.UserId, SpaceRole.Reader, ct);
        if (!found.TryGet(out var access, out var failure))
            return ProblemResult.From(failure);

        var users = db.Users.AsNoTracking().Where(u => u.Status == UserStatus.Active);
        var text = query?.Trim();
        if (!string.IsNullOrEmpty(text))
        {
            var pattern = $"%{text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            users = users.Where(u => EF.Functions.ILike(u.Login, pattern) || EF.Functions.ILike(u.FullName, pattern));
        }
        // the role rule is in the domain, so the filter on who sees the space runs here; members of the space come first,
        // before the instance admins and, in an Everyone space, everybody else
        var members = access.Space.Members.Select(m => m.UserId).ToHashSet();
        var people = (await users.ToListAsync(ct))
            .Select(u => (User: u, Role: SpaceAccess.RoleOf(access.Space, u)))
            .Where(p => p.Role is not null)
            .OrderBy(p => members.Contains(p.User.Id) ? 0 : 1)
            .ThenBy(p => p.User.FullName, StringComparer.OrdinalIgnoreCase)
            .Take(Limit)
            .Select(p => new PersonItem(p.User.Id, p.User.Login, p.User.FullName, p.Role!.Value))
            .ToList();
        return TypedResults.Ok(people);
    }
}
