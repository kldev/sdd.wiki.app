using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;

namespace SddWiki.Persistence.Configurations;

internal sealed class SpaceConfiguration : IEntityTypeConfiguration<Space>
{
    public void Configure(EntityTypeBuilder<Space> builder)
    {
        builder.ToTable("spaces", t => t.HasCheckConstraint("ck_spaces_key", "key ~ '^[A-Z0-9]{2,6}$'"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        // stored upper-case (Space.NormalizeKey), the first segment of every path in the space
        builder.Property(s => s.Key).HasMaxLength(6);
        builder.HasIndex(s => s.Key).IsUnique();
        builder.Property(s => s.Name).HasMaxLength(Space.NameMaxLength);
        builder.Property(s => s.Description).HasMaxLength(Space.DescriptionMaxLength);
        builder.Property(s => s.Visibility).HasConversion<string>().HasMaxLength(16);
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.CreatedById).OnDelete(DeleteBehavior.Restrict);
        // members are part of the space aggregate, kept in the private list
        builder.HasMany(s => s.Members).WithOne().HasForeignKey(m => m.SpaceId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Members).HasField("_members").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SpaceMemberConfiguration : IEntityTypeConfiguration<SpaceMember>
{
    public void Configure(EntityTypeBuilder<SpaceMember> builder)
    {
        builder.ToTable("space_members");
        builder.HasKey(m => new { m.SpaceId, m.UserId });
        builder.Property(m => m.Role).HasConversion<string>().HasMaxLength(16);
        // "which spaces is this person in" (the space list and the user's screen)
        builder.HasIndex(m => m.UserId);
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.AddedById).OnDelete(DeleteBehavior.Restrict);
    }
}
