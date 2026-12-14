using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence.Specs;

namespace SddWiki.Persistence.Configurations;

public sealed class SpecConfiguration : IEntityTypeConfiguration<Spec>
{
    /// <summary>The shadow column with the words of a spec, computed by PostgreSQL (see docs/search.md).</summary>
    public const string SearchVector = "SearchVector";

    public void Configure(EntityTypeBuilder<Spec> builder)
    {
        builder.ToTable("specs");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Ignore(s => s.Key);
        builder.Ignore(s => s.DesignChangedAfterApproval);
        builder.Property(s => s.Title).HasMaxLength(Spec.TitleMaxLength);
        builder.Property(s => s.Summary).HasMaxLength(Spec.SummaryMaxLength);
        builder.Property(s => s.Phase).HasConversion<string>().HasMaxLength(16);
        // two transactions changing the same spec: the second one fails instead of overwriting the first
        builder.Property(s => s.Revision).IsConcurrencyToken();
        builder.Property(s => s.SearchRequirements).HasColumnName("search_requirements");
        builder.Property(s => s.SearchDetails).HasColumnName("search_details");
        // what search looks in, kept by PostgreSQL: key and title weigh most, then summary and requirements, then tasks and
        // design (cut to 200 000 characters: a tsvector holds at most 1 MB). The key is written "SPEC 07": PostgreSQL would
        // read "SPEC-07" as "spec" and the number -07, which a search for "SPEC-07" (spec, 07) never finds
        builder
            .Property<NpgsqlTsVector>(SearchVector)
            .HasColumnName("search_vector")
            .HasComputedColumnSql(
                """
                setweight(to_tsvector('simple', 'SPEC ' || CASE WHEN number < 10 THEN '0' ELSE '' END || number::text || ' ' || title), 'A')
                || setweight(to_tsvector('simple', coalesce(summary, '') || ' ' || left(search_requirements, 200000)), 'B')
                || setweight(to_tsvector('simple', left(search_details, 200000)), 'C')
                """,
                stored: true
            );
        builder.HasIndex(SearchVector).HasMethod("GIN");
        // SPEC-07 names one spec in a space
        builder.HasIndex(s => new { s.SpaceId, s.Number }).IsUnique();
        builder.HasOne<Space>().WithMany().HasForeignKey(s => s.SpaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.OwnerId).OnDelete(DeleteBehavior.Restrict);

        // everything below is part of the spec aggregate, kept in private lists
        builder.HasMany(s => s.Requirements).WithOne().HasForeignKey(r => r.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Requirements).HasField("_requirements").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.Tasks).WithOne().HasForeignKey(t => t.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Tasks).HasField("_tasks").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.Approvals).WithOne().HasForeignKey(a => a.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Approvals).HasField("_approvals").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.PhaseChanges).WithOne().HasForeignKey(c => c.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.PhaseChanges).HasField("_phaseChanges").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.DesignVersions).WithOne().HasForeignKey(v => v.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.DesignVersions).HasField("_designVersions").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(s => s.Changes).WithOne().HasForeignKey(c => c.SpecId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Changes).HasField("_changes").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SpecRequirementConfiguration : IEntityTypeConfiguration<SpecRequirement>
{
    public void Configure(EntityTypeBuilder<SpecRequirement> builder)
    {
        builder.ToTable("spec_requirements");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Ignore(r => r.Code);
        builder.HasIndex(r => new { r.SpecId, r.Number }).IsUnique();
        builder.Property(r => r.Title).HasMaxLength(Spec.TitleMaxLength);
        builder.Property(r => r.Story).HasMaxLength(Spec.StoryMaxLength);
        builder.Property(r => r.Hash).HasMaxLength(64);
        builder.Property(r => r.ApprovedHash).HasMaxLength(64);
        builder.Property(r => r.State).HasConversion<string>().HasMaxLength(16);
        builder.HasMany(r => r.Criteria).WithOne().HasForeignKey(c => c.RequirementId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Criteria).HasField("_criteria").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SpecCriterionConfiguration : IEntityTypeConfiguration<SpecCriterion>
{
    public void Configure(EntityTypeBuilder<SpecCriterion> builder)
    {
        builder.ToTable("spec_criteria");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasIndex(c => new { c.RequirementId, c.Number }).IsUnique();
        builder.Property(c => c.Text).HasMaxLength(Spec.CriterionMaxLength);
    }
}

internal sealed class SpecTaskConfiguration : IEntityTypeConfiguration<SpecTask>
{
    public void Configure(EntityTypeBuilder<SpecTask> builder)
    {
        builder.ToTable("spec_tasks");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Ignore(t => t.Code);
        builder.HasIndex(t => new { t.SpecId, t.Number }).IsUnique();
        builder.Property(t => t.Title).HasMaxLength(Spec.TitleMaxLength);
        builder.Property(t => t.Notes).HasMaxLength(Spec.NotesMaxLength);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.PullRequest).HasMaxLength(Spec.PullRequestMaxLength);
        // requirement ids inside the same spec; removing a requirement takes it out of the list in the domain
        builder.PrimitiveCollection(t => t.CoveredRequirementIds);
        // "tasks assigned to me"
        builder.HasIndex(t => t.AssigneeId);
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

internal sealed class SpecDesignVersionConfiguration : IEntityTypeConfiguration<SpecDesignVersion>
{
    public void Configure(EntityTypeBuilder<SpecDesignVersion> builder)
    {
        builder.ToTable("spec_design_versions");
        builder.HasKey(v => new { v.SpecId, v.Number });
        builder.Property(v => v.Note).HasMaxLength(Spec.NoteMaxLength);
        builder.HasOne<User>().WithMany().HasForeignKey(v => v.AuthorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SpecChangeConfiguration : IEntityTypeConfiguration<SpecChange>
{
    public void Configure(EntityTypeBuilder<SpecChange> builder)
    {
        builder.ToTable("spec_changes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.Target).HasMaxLength(32);
        builder.Property(c => c.Summary).HasMaxLength(SpecChange.SummaryMaxLength);
        builder.Property(c => c.Source).HasConversion<string>().HasMaxLength(8);
        builder.HasIndex(c => new { c.SpecId, c.ChangedAt });
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SpecCounterConfiguration : IEntityTypeConfiguration<SpecCounter>
{
    public void Configure(EntityTypeBuilder<SpecCounter> builder)
    {
        builder.ToTable("spec_counters");
        builder.HasKey(c => c.SpaceId);
        builder.HasOne<Space>().WithMany().HasForeignKey(c => c.SpaceId).OnDelete(DeleteBehavior.Cascade);
    }
}
