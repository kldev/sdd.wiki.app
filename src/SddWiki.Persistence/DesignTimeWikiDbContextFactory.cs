using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SddWiki.Persistence;

/// <summary>
/// Used only by `dotnet ef` (migrations add, script). Adding a migration needs no database;
/// commands that touch one read SDDWIKI_DESIGN_DB, otherwise the local compose database.
/// </summary>
internal sealed class DesignTimeWikiDbContextFactory : IDesignTimeDbContextFactory<WikiDbContext>
{
    public WikiDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("SDDWIKI_DESIGN_DB")
            ?? "Host=127.0.0.1;Port=5433;Database=sddwiki;Username=sddwiki;Password=sddwiki-local";
        var options = new DbContextOptionsBuilder<WikiDbContext>();
        options.UseWikiDatabase(connectionString);
        return new WikiDbContext(options.Options);
    }
}
