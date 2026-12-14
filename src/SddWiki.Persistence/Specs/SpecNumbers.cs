using Microsoft.EntityFrameworkCore;

namespace SddWiki.Persistence.Specs;

/// <summary>The last spec number given in a space; numbers are never given twice, even after a spec is deleted.</summary>
public sealed class SpecCounter
{
    public Guid SpaceId { get; init; }
    public int Last { get; init; }
}

public static class SpecNumbers
{
    extension(WikiDbContext db)
    {
        /// <summary>
        /// The next spec number in the space (1, 2, …), taken in one statement: two people creating a spec at the same
        /// time get different numbers. Runs inside the caller's transaction, so a refused command gives the number back.
        /// </summary>
        public async Task<int> NextSpecNumberAsync(Guid spaceId, CancellationToken ct)
        {
            var numbers = await db
                .Database.SqlQuery<int>(
                    $"""
                    INSERT INTO wiki.spec_counters (space_id, last) VALUES ({spaceId}, 1)
                    ON CONFLICT (space_id) DO UPDATE SET last = wiki.spec_counters.last + 1
                    RETURNING last AS "Value"
                    """
                )
                .ToListAsync(ct);
            return numbers.Single();
        }
    }
}
