using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;

namespace SddWiki.Persistence.Configurations;

public sealed class PageConfiguration : IEntityTypeConfiguration<Page>
{
    /// <summary>The shadow column with the page's text-search document (not part of the domain).</summary>
    public const string SearchVector = "SearchVector";

    public void Configure(EntityTypeBuilder<Page> builder)
    {
        builder.ToTable("pages");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Path).HasMaxLength(ContentPath.MaxLength);
        builder.Property(p => p.PathKey).HasMaxLength(ContentPath.MaxLength);
        // one live page per path in a space; deleted pages keep their path and do not block a new one
        builder.HasIndex(p => new { p.SpaceId, p.PathKey }).IsUnique().HasFilter("deleted_at IS NULL");
        builder.Property(p => p.Title).HasMaxLength(FrontMatter.TitleMaxLength);
        builder.Property(p => p.Summary).HasMaxLength(FrontMatter.SummaryMaxLength);
        builder.Property(p => p.Tags).HasColumnType("text[]");
        // search: computed by PostgreSQL from the columns (no trigger, no code in SQL). "simple" keeps words as written,
        // so Polish and English both work, without stemming. Weights: title A, path and summary B, text C. The text is
        // cut to 200 000 characters, because a tsvector holds at most 1 MB.
        builder
            .Property<NpgsqlTsVector>(SearchVector)
            .HasColumnName("search_vector")
            .HasComputedColumnSql(
                """
                setweight(to_tsvector('simple', title), 'A')
                || setweight(to_tsvector('simple', translate(path, '/-_.', '    ')), 'B')
                || setweight(to_tsvector('simple', coalesce(summary, '')), 'B')
                || setweight(to_tsvector('simple', left(content, 200000)), 'C')
                """,
                stored: true
            );
        builder.HasIndex(SearchVector).HasMethod("GIN");
        // two saves on the same version: the second UPDATE finds nothing and becomes page.version_conflict
        builder.Property(p => p.CurrentVersion).IsConcurrencyToken();
        builder.HasOne<Space>().WithMany().HasForeignKey(p => p.SpaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.UpdatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Links).WithOne().HasForeignKey(l => l.PageId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Links).HasField("_links").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PageVersionConfiguration : IEntityTypeConfiguration<PageVersion>
{
    public void Configure(EntityTypeBuilder<PageVersion> builder)
    {
        builder.ToTable("page_versions");
        builder.HasKey(v => new { v.PageId, v.Number });
        builder.Property(v => v.Note).HasMaxLength(Page.NoteMaxLength);
        builder.Property(v => v.Origin).HasConversion<string>().HasMaxLength(16);
        builder.HasOne<Page>().WithMany().HasForeignKey(v => v.PageId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(v => v.AuthorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PageLinkConfiguration : IEntityTypeConfiguration<PageLink>
{
    public void Configure(EntityTypeBuilder<PageLink> builder)
    {
        builder.ToTable("page_links");
        builder.HasKey(l => new
        {
            l.PageId,
            l.TargetSpaceKey,
            l.TargetPathKey,
        });
        builder.Property(l => l.TargetSpaceKey).HasMaxLength(6);
        builder.Property(l => l.TargetPath).HasMaxLength(ContentPath.MaxLength);
        builder.Property(l => l.TargetPathKey).HasMaxLength(ContentPath.MaxLength);
        // "Linked from": who points at this page
        builder.HasIndex(l => new { l.TargetSpaceKey, l.TargetPathKey });
    }
}

internal sealed class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> builder)
    {
        builder.ToTable("folders");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.Path).HasMaxLength(ContentPath.MaxLength);
        builder.Property(f => f.PathKey).HasMaxLength(ContentPath.MaxLength);
        builder.HasIndex(f => new { f.SpaceId, f.PathKey }).IsUnique();
        builder.HasOne<Space>().WithMany().HasForeignKey(f => f.SpaceId).OnDelete(DeleteBehavior.Cascade);
    }
}
