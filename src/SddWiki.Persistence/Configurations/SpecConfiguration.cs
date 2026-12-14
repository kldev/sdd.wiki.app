using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;

namespace SddWiki.Persistence.Configurations;

internal sealed class SpecConfiguration : IEntityTypeConfiguration<Spec>
{
    public void Configure(EntityTypeBuilder<Spec> builder)
    {
        builder.ToTable("specs");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Folder).HasMaxLength(ContentPath.MaxLength);
        builder.Property(s => s.FolderKey).HasMaxLength(ContentPath.MaxLength);
        builder.Property(s => s.Key).HasMaxLength(16);
        builder.Property(s => s.Title).HasMaxLength(Spec.TitleMaxLength);
        builder.Property(s => s.Phase).HasConversion<string>().HasMaxLength(16);
        // one spec per folder; the key too, so SPEC-07 names one spec in a space
        builder.HasIndex(s => new { s.SpaceId, s.FolderKey }).IsUnique();
        builder.HasIndex(s => new { s.SpaceId, s.Key }).IsUnique();
        builder.Ignore(s => s.FilesMissing);
        builder.HasOne<Space>().WithMany().HasForeignKey(s => s.SpaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.OwnerId).OnDelete(DeleteBehavior.Restrict);

        // requirements, tasks, approvals and phase changes are part of the spec aggregate, kept in private lists
        builder.HasMany(s => s.Requirements).WithOne().HasForeignKey(r => r.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Requirements).HasField("_requirements").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.Tasks).WithOne().HasForeignKey(t => t.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Tasks).HasField("_tasks").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.Approvals).WithOne().HasForeignKey(a => a.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Approvals).HasField("_approvals").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.PhaseChanges).WithOne().HasForeignKey(c => c.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.PhaseChanges).HasField("_phaseChanges").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SpecRequirementConfiguration : IEntityTypeConfiguration<SpecRequirement>
{
    public void Configure(EntityTypeBuilder<SpecRequirement> builder)
    {
        builder.ToTable("spec_requirements");
        builder.HasKey(r => new { r.SpecId, r.Code });
        builder.Property(r => r.Code).HasMaxLength(8);
        builder.Property(r => r.Title).HasMaxLength(Spec.ItemTitleMaxLength);
        builder.PrimitiveCollection(r => r.Criteria);
        builder.Property(r => r.Hash).HasMaxLength(64);
        builder.Property(r => r.ApprovedHash).HasMaxLength(64);
        builder.Property(r => r.State).HasConversion<string>().HasMaxLength(16);
    }
}

internal sealed class SpecTaskConfiguration : IEntityTypeConfiguration<SpecTask>
{
    public void Configure(EntityTypeBuilder<SpecTask> builder)
    {
        builder.ToTable("spec_tasks");
        builder.HasKey(t => new { t.SpecId, t.Code });
        builder.Property(t => t.Code).HasMaxLength(8);
        builder.Property(t => t.Title).HasMaxLength(Spec.ItemTitleMaxLength);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.OwnerLogin).HasMaxLength(Spec.OwnerLoginMaxLength);
        builder.PrimitiveCollection(t => t.Covers);
        builder.Property(t => t.PullRequest).HasMaxLength(Spec.PullRequestMaxLength);
        // an account is never deleted, but the file may name one that is not there: no hard link needed beyond SetNull
        builder.HasOne<User>().WithMany().HasForeignKey(t => t.AssigneeId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class SpecApprovalConfiguration : IEntityTypeConfiguration<SpecApproval>
{
    public void Configure(EntityTypeBuilder<SpecApproval> builder)
    {
        builder.ToTable("spec_approvals");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Phase).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Comment).HasMaxLength(Spec.CommentMaxLength);
        // "what waits for me to approve"
        builder.HasIndex(a => new { a.ApproverId, a.Status });
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.ApproverId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.RequestedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SpecPhaseChangeConfiguration : IEntityTypeConfiguration<SpecPhaseChange>
{
    public void Configure(EntityTypeBuilder<SpecPhaseChange> builder)
    {
        builder.ToTable("spec_phase_changes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.FromPhase).HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.ToPhase).HasConversion<string>().HasMaxLength(16);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }
}
