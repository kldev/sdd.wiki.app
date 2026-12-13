using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;

namespace SddWiki.Persistence.Configurations;

internal sealed class AccountLinkRequestConfiguration : IEntityTypeConfiguration<AccountLinkRequest>
{
    public void Configure(EntityTypeBuilder<AccountLinkRequest> builder)
    {
        builder.ToTable("account_link_requests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Issuer).HasMaxLength(ExternalIdentity.IssuerMaxLength);
        builder.Property(r => r.Subject).HasMaxLength(ExternalIdentity.SubjectMaxLength);
        builder.Property(r => r.Email).HasMaxLength(AccountRules.EmailMaxLength);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(16);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.DecidedById).OnDelete(DeleteBehavior.Restrict);
        // one waiting request per identity
        builder
            .HasIndex(r => new { r.Issuer, r.Subject })
            .IsUnique()
            .HasFilter("status = 'Pending'")
            .HasDatabaseName("ix_account_link_requests_pending_identity");
    }
}
