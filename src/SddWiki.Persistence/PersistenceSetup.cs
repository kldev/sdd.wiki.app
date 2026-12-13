using Microsoft.EntityFrameworkCore;

namespace SddWiki.Persistence;

public static class PersistenceSetup
{
    /// <summary>Name of the connection string in configuration (env ConnectionStrings__Wiki).</summary>
    public const string ConnectionStringName = "Wiki";

    extension(DbContextOptionsBuilder options)
    {
        /// <summary>PostgreSQL with the migrations history in the wiki schema - the same setup for the Api, the Migrator and dotnet ef.</summary>
        public void UseWikiDatabase(string connectionString) =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable(WikiDbContext.MigrationsHistoryTable, WikiDbContext.Schema)
            );
    }
}
