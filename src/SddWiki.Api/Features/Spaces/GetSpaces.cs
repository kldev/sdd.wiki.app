using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Security;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Spaces;

/// <summary>
/// GET /api/spaces - the spaces the person may see, with their role. A Members space they are not in is not listed at
/// all; archived ones are listed (read-only) unless archived=false.
/// </summary>
public static class GetSpaces
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Spaces.List, Endpoint).WithName("Get spaces").WithSummary("Spaces I can see");

    internal static async Task<Ok<List<SpaceItem>>> Endpoint(
        [Description("false hides archived spaces (the menu); omitted lists them too.")] bool? archived,
        CurrentUser current,
        WikiDbContext db,
        CancellationToken ct
    )
    {
        var me = await db.Users.AsNoTracking().SingleAsync(u => u.Id == current.UserId, ct);
        var instanceAdmin = me.Role is GlobalRole.Owner or GlobalRole.Admin;

        var spaces = db.Spaces.AsNoTracking().Include(s => s.Members).AsQueryable();
        if (!instanceAdmin)
            spaces = spaces.Where(s => s.Visibility == SpaceVisibility.Everyone || s.Members.Any(m => m.UserId == me.Id));
        if (archived == false)
            spaces = spaces.Where(s => s.ArchivedAt == null);

        var items = (await spaces.OrderBy(s => s.Name).ToListAsync(ct))
            .Select(s => (Space: s, Role: SpaceAccess.RoleOf(s, me)))
            .Where(s => s.Role is not null)
            .Select(s => s.Space.ToItem(s.Role!.Value))
            .ToList();
        return TypedResults.Ok(items);
    }
}
