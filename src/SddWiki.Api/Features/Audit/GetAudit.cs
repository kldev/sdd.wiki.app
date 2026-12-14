using System.ComponentModel;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Security;
using SddWiki.Domain.Audit;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Audit;

/// <summary>Groups of the audit screen; each is a set of kinds.</summary>
public enum AuditGroup
{
    Security,
    Content,
    Backups,
}

/// <summary>One line of the audit log, with the person's login and name when the account still exists.</summary>
public sealed record AuditItem(
    Guid Id,
    DateTimeOffset At,
    Guid? UserId,
    string? UserLogin,
    string? UserName,
    [property: Description("The login typed on the sign-in page; only for a refused sign-in.")] string? Login,
    AuditKind Kind,
    string Target,
    AuditResult Result,
    string? Details,
    string? IpAddress,
    AuditVia Via
);

public sealed record AuditPage(List<AuditItem> Items, int Total, int Page, int PageSize);

/// <summary>The filters of the list and the export, from the query string.</summary>
public sealed record AuditFilter(
    [property: Description("A group of kinds: Security, Content or Backups.")] AuditGroup? Group,
    [property: Description("One kind; wins over the group.")] AuditKind? Kind,
    [property: Description("Only what this person did.")] Guid? UserId,
    [property: Description("Only successful or only refused.")] AuditResult? Result,
    [property: Description("Part of the target, the details, the typed login or the address.")] string? Search,
    [property: Description("From this moment (inclusive).")] DateTimeOffset? From,
    [property: Description("Until this moment (exclusive).")] DateTimeOffset? To
);

/// <summary>GET /api/audit (a page, newest first) and GET /api/audit/export (CSV) - for an admin or the owner.</summary>
public static class GetAudit
{
    public const int MaxPageSize = 200;
    public const int MaxExportRows = 50_000;

    internal static readonly AuditKind[] SecurityKinds =
    [
        AuditKind.SignIn,
        AuditKind.SignInFailed,
        AuditKind.AccountLocked,
        AuditKind.Account,
        AuditKind.Permission,
        AuditKind.Settings,
    ];

    internal static readonly AuditKind[] ContentKinds =
    [
        AuditKind.Space,
        AuditKind.Edit,
        AuditKind.Upload,
        AuditKind.Download,
        AuditKind.Spec,
    ];

    internal static readonly AuditKind[] BackupKinds = [AuditKind.Backup, AuditKind.Restore];

    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(ApiEndpoints.Audit.List, List).WithName("Get audit log").WithSummary("Audit entries, newest first, a page at a time");
        group.MapGet(ApiEndpoints.Audit.Export, Export).WithName("Export audit log").WithSummary("The filtered audit log as CSV");
    }

    private static async Task<Ok<AuditPage>> List(
        WikiDbContext db,
        [AsParameters] AuditFilter filter,
        [Description("From 1.")] int? page,
        [Description($"At most 200, default 50.")] int? pageSize,
        CancellationToken ct
    )
    {
        var size = Math.Clamp(pageSize ?? 50, 1, MaxPageSize);
        var number = Math.Max(page ?? 1, 1);
        var entries = db.Filtered(filter);
        var total = await entries.CountAsync(ct);
        var items = await entries
            .OrderByDescending(a => a.At)
            .ThenByDescending(a => a.Id)
            .Skip((number - 1) * size)
            .Take(size)
            .Items(db)
            .ToListAsync(ct);
        return TypedResults.Ok(new AuditPage(items, total, number, size));
    }

    private static async Task<FileContentHttpResult> Export(
        WikiDbContext db,
        AuditLog audit,
        CurrentUser me,
        TimeProvider clock,
        [AsParameters] AuditFilter filter,
        CancellationToken ct
    )
    {
        var items = await db.Filtered(filter)
            .OrderByDescending(a => a.At)
            .ThenByDescending(a => a.Id)
            .Take(MaxExportRows)
            .Items(db)
            .ToListAsync(ct);
        // exporting the log is itself worth a line
        await audit.RecordNowAsync(me.UserId, AuditKind.Download, "audit log", $"{items.Count} entries as .csv", ct);
        var name = $"audit-{clock.GetUtcNow():yyyyMMdd-HHmm}.csv";
        return TypedResults.File(Csv(items), "text/csv; charset=utf-8", name);
    }

    internal static byte[] Csv(IEnumerable<AuditItem> items)
    {
        var text = new StringBuilder("at,user,name,typed login,kind,target,result,details,address,via\r\n");
        foreach (var a in items)
            text.AppendJoin(
                    ',',
                    Cell(a.At.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
                    Cell(a.UserLogin),
                    Cell(a.UserName),
                    Cell(a.Login),
                    Cell(a.Kind.ToString()),
                    Cell(a.Target),
                    Cell(a.Result.ToString()),
                    Cell(a.Details),
                    Cell(a.IpAddress),
                    Cell(a.Via.ToString())
                )
                .Append("\r\n");
        // a BOM, so a spreadsheet opens Polish letters right
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    /// <summary>
    /// Quoted when needed; a cell starting like a formula gets a leading apostrophe, so a spreadsheet does not run a
    /// typed login such as "=HYPERLINK(...)".
    /// </summary>
    private static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return "";
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\r', '\n']) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    extension(WikiDbContext db)
    {
        private IQueryable<AuditEntry> Filtered(AuditFilter filter)
        {
            var entries = db.AuditEntries.AsNoTracking();
            if (filter.Kind is { } kind)
                entries = entries.Where(a => a.Kind == kind);
            else if (filter.Group is { } group)
            {
                var kinds = group switch
                {
                    AuditGroup.Security => SecurityKinds,
                    AuditGroup.Content => ContentKinds,
                    _ => BackupKinds,
                };
                entries = entries.Where(a => kinds.Contains(a.Kind));
            }
            if (filter.UserId is { } userId)
                entries = entries.Where(a => a.UserId == userId);
            if (filter.Result is { } result)
                entries = entries.Where(a => a.Result == result);
            if (filter.From is { } from)
                entries = entries.Where(a => a.At >= from);
            if (filter.To is { } to)
                entries = entries.Where(a => a.At < to);
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var pattern = "%" + filter.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
                entries = entries.Where(a =>
                    EF.Functions.ILike(a.Target, pattern, "\\")
                    || EF.Functions.ILike(a.Details ?? "", pattern, "\\")
                    || EF.Functions.ILike(a.Login ?? "", pattern, "\\")
                    || EF.Functions.ILike(a.IpAddress ?? "", pattern, "\\")
                    || db.Users.Any(u =>
                        u.Id == a.UserId && (EF.Functions.ILike(u.Login, pattern, "\\") || EF.Functions.ILike(u.FullName, pattern, "\\"))
                    )
                );
            }
            return entries;
        }
    }

    extension(IQueryable<AuditEntry> entries)
    {
        private IQueryable<AuditItem> Items(WikiDbContext db) =>
            from a in entries
            join u in db.Users on a.UserId equals u.Id into people
            from u in people.DefaultIfEmpty()
            select new AuditItem(
                a.Id,
                a.At,
                a.UserId,
                u == null ? null : u.Login,
                u == null ? null : u.FullName,
                a.Login,
                a.Kind,
                a.Target,
                a.Result,
                a.Details,
                a.IpAddress,
                a.Via
            );
    }
}

/// <summary>The audit log (/api/audit), for an admin or the owner only.</summary>
internal sealed class AuditEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app) => GetAudit.Map(app.MapGroup("").WithTags("Audit").RequireAuthorization(WikiPolicies.Admin));
}
