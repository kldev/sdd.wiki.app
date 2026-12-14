using SddWiki.Api.Security;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Audit;

/// <summary>
/// Writes audit entries from the handlers. The entry is only added to the context: the command's transaction saves it
/// with the change, and a refused command (rolled back) leaves none - except where the handler records the refusal as
/// a success of its own, like a wrong password. The address and "via MCP" come from the request.
/// </summary>
public sealed class AuditLog(WikiDbContext db, IHttpContextAccessor http, TimeProvider clock)
{
    public void Record(
        Guid? actorId,
        AuditKind kind,
        string target,
        string? details = null,
        AuditResult result = AuditResult.Success,
        string? login = null,
        AuditVia? via = null
    ) =>
        db.AuditEntries.Add(
            AuditEntry.Create(
                kind,
                target,
                actorId,
                clock.GetUtcNow(),
                via ?? (ChangeOrigin.Current == ChangeSource.Mcp ? AuditVia.Mcp : AuditVia.Web),
                result,
                details,
                http.HttpContext?.Connection.RemoteIpAddress?.ToString(),
                login
            )
        );

    /// <summary>For a read outside a command (a download): records and saves at once, as there is no transaction to do it.</summary>
    public async Task RecordNowAsync(Guid? actorId, AuditKind kind, string target, string? details, CancellationToken ct)
    {
        Record(actorId, kind, target, details);
        await db.SaveChangesAsync(ct);
    }
}
