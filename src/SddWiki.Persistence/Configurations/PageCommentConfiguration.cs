using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;

namespace SddWiki.Persistence.Configurations;

internal sealed class PageCommentConfiguration : IEntityTypeConfiguration<PageComment>
{
    public void Configure(EntityTypeBuilder<PageComment> builder)
    {
        builder.ToTable("page_comments");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Body).HasMaxLength(PageComment.BodyMaxLength);
        builder.HasIndex(c => new { c.PageId, c.CreatedAt });
        builder.HasIndex(c => c.ThreadId);
        // comments go with their page; a page is only soft-deleted, so they stay while it can come back
        builder.HasOne<Page>().WithMany().HasForeignKey(c => c.PageId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PageComment>().WithMany().HasForeignKey(c => c.ThreadId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.ResolvedById).OnDelete(DeleteBehavior.SetNull);
    }
}
