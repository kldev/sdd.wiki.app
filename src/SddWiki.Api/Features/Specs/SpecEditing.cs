using Microsoft.EntityFrameworkCore;
using SddWiki.Domain;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Specs;

/// <summary>What every change of a spec answers: the code it touched (R3, T5) and the revision to send with the next change.</summary>
public sealed record SpecSaved(string Key, string? Code, int Revision);

/// <summary>Who may run a spec command.</summary>
internal enum SpecRight
{
    /// <summary>Requirements, design, tasks: an Editor of a space that is not archived.</summary>
    Edit,

    /// <summary>Phase, owner, approval requests: the owner of the spec or an Admin of the space.</summary>
    Manage,

    /// <summary>Deleting the spec: an Admin of the space.</summary>
    Delete,
}

/// <summary>The common steps of a spec command: find it, check the right, change it, write it and catch a parallel change.</summary>
internal static class SpecEditing
{
    public static Failure Stale(string key) =>
        Fail.Conflict(
            new Problem(
                "spec.stale",
                "/revision",
                $"{key} was changed by someone else in the meantime. Load it again and repeat your change."
            )
        );

    extension(WikiDbContext db)
    {
        public async Task<Result<SpecAccess>> SpecWithRightAsync(
            string spaceKey,
            string specKey,
            Guid actorId,
            SpecRight right,
            CancellationToken ct
        )
        {
            var found = await db.SpecForAsync(spaceKey, specKey, actorId, SpaceRole.Editor, ct);
            if (!found.TryGet(out var access, out var failure))
                return failure;
            return right switch
            {
                SpecRight.Manage when !access.CanManage => SpecViews.NotManager(),
                SpecRight.Delete when !access.CanDelete => Fail.Forbidden(
                    new Problem("spec.delete_denied", null, "Only an Admin of the space can delete a spec.")
                ),
                _ => access,
            };
        }

        /// <summary>
        /// Runs <paramref name="change"/> on the spec and writes it now, inside the command's transaction: when another
        /// transaction wrote the same spec first, the revision no longer matches and the answer is 409 spec.stale.
        /// </summary>
        public async Task<Result<SpecSaved>> ChangeSpecAsync(
            string spaceKey,
            string specKey,
            Guid actorId,
            SpecRight right,
            Func<SpecAccess, Task<Result<string>>> change,
            CancellationToken ct
        )
        {
            var found = await db.SpecWithRightAsync(spaceKey, specKey, actorId, right, ct);
            if (!found.TryGet(out var access, out var failure))
                return failure;
            if (!(await change(access)).TryGet(out var code, out failure))
                return failure;
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Stale(access.Spec.Key);
            }
            return new SpecSaved(access.Spec.Key, code.Length == 0 ? null : code, access.Spec.Revision);
        }
    }

    extension<T>(Result<T> result)
        where T : notnull
    {
        /// <summary>The code of what was touched (empty: the spec itself), as <see cref="WikiDbContext.ChangeSpecAsync"/> expects it.</summary>
        public Task<Result<string>> Touched(Func<T, string> code) => Task.FromResult(result.Map(code));
    }
}
