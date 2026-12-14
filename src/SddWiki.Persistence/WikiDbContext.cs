using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;
using SddWiki.Domain.Backups;
using SddWiki.Domain.Content;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence.Security;

namespace SddWiki.Persistence;

/// <summary>The wiki database: every table lives in the <see cref="Schema"/> schema, migrations are applied by SddWiki.Migrator.</summary>
public sealed class WikiDbContext(DbContextOptions<WikiDbContext> options) : DbContext(options)
{
    public const string Schema = "wiki";

    /// <summary>Name of the EF migrations history table, in the same schema as the data.</summary>
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<User> Users => Set<User>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => Set<PersonalAccessToken>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<PageComment> PageComments => Set<PageComment>();
    public DbSet<BackupSettings> BackupSettings => Set<BackupSettings>();
    public DbSet<Backup> Backups => Set<Backup>();
    public DbSet<RestoreRun> RestoreRuns => Set<RestoreRun>();
    public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();
    public DbSet<OidcSettings> OidcSettings => Set<OidcSettings>();
    public DbSet<AccountLinkRequest> AccountLinkRequests => Set<AccountLinkRequest>();
    public DbSet<Space> Spaces => Set<Space>();
    public DbSet<Page> Pages => Set<Page>();
    public DbSet<PageVersion> PageVersions => Set<PageVersion>();
    public DbSet<PageLink> PageLinks => Set<PageLink>();
    public DbSet<Folder> Folders => Set<Folder>();
    public DbSet<Spec> Specs => Set<Spec>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WikiDbContext).Assembly);
        SnakeCaseNames.Apply(modelBuilder);
    }
}
