using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;

namespace SddWiki.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        // stored lower-case (AccountRules.NormalizeLogin), so a plain unique index is case-insensitive in effect
        builder.Property(u => u.Login).HasMaxLength(AccountRules.LoginMaxLength);
        builder.HasIndex(u => u.Login).IsUnique();
        builder.Property(u => u.FullName).HasMaxLength(AccountRules.FullNameMaxLength);
        builder.Property(u => u.Email).HasMaxLength(AccountRules.EmailMaxLength);
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(16);
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(u => u.AuthSource).HasConversion<string>().HasMaxLength(16);
        builder.Property(u => u.PasswordHash).HasMaxLength(100);
        // identities are part of the account aggregate, kept in the private list
        builder.HasMany(u => u.ExternalIdentities).WithOne().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(u => u.ExternalIdentities).HasField("_externalIdentities").UsePropertyAccessMode(PropertyAccessMode.Field);
        // exactly one owner per instance
        builder.HasIndex(u => u.Role).IsUnique().HasFilter("role = 'Owner'").HasDatabaseName("ix_users_single_owner");
    }
}
