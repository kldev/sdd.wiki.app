using SddWiki.Persistence;

namespace SddWiki.Api.Startup.Services;

public static class PersistenceServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>PostgreSQL through EF Core. The Api only reads and writes data; SddWiki.Migrator applies migrations.</summary>
        public void AddWikiPersistence()
        {
            var connectionString = builder.Configuration.GetConnectionString(PersistenceSetup.ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Missing connection string ConnectionStrings:{PersistenceSetup.ConnectionStringName} (env ConnectionStrings__{PersistenceSetup.ConnectionStringName})."
                );
            builder.Services.AddDbContext<WikiDbContext>(options => options.UseWikiDatabase(connectionString));
        }
    }
}
