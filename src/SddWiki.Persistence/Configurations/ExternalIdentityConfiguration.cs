using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;

namespace SddWiki.Persistence.Configurations;

internal sealed class ExternalIdentityConfiguration : IEntityTypeConfiguration<ExternalIdentity>
{
    public void Configure(EntityTypeBuilder<ExternalIdentity> builder)
    {
        builder.ToTable("external_identities");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Issuer).HasMaxLength(ExternalIdentity.IssuerMaxLength);
        builder.Property(i => i.Subject).HasMaxLength(ExternalIdentity.SubjectMaxLength);
        builder.Property(i => i.EmailFromToken).HasMaxLength(AccountRules.EmailMaxLength);
        // issuer + subject point at exactly one account; one account has at most one identity per issuer
        builder.HasIndex(i => new { i.Issuer, i.Subject }).IsUnique();
        builder.HasIndex(i => new { i.UserId, i.Issuer }).IsUnique();
    }
}
