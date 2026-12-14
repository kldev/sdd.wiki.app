using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Audit;

namespace SddWiki.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entries");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Kind).HasConversion<string>().HasMaxLength(24);
        builder.Property(a => a.Result).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Via).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Target).HasMaxLength(AuditEntry.TargetMaxLength);
        builder.Property(a => a.Details).HasMaxLength(AuditEntry.DetailsMaxLength);
        builder.Property(a => a.Login).HasMaxLength(AuditEntry.LoginMaxLength);
        builder.Property(a => a.IpAddress).HasMaxLength(AuditEntry.AddressMaxLength);
        // newest first, by kind or by person
        builder.HasIndex(a => a.At);
        builder.HasIndex(a => new { a.Kind, a.At });
        builder.HasIndex(a => new { a.UserId, a.At });
        // the log outlives a deleted account: the entry keeps the id, the name is gone
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}
